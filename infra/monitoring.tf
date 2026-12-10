variable "admin_cidr" {
  description = "Your public IP as a /32 CIDR; only this address can open the Nagios web interface"
  type        = string
}

variable "monitor_instance_type" {
  description = "Instance type of the Nagios server"
  type        = string
  default     = "t3.small"
}

# ---------------------------------------------------------------- network
resource "aws_security_group" "monitor" {
  name        = "${var.project}-monitor"
  description = "Nagios monitoring server"
  vpc_id      = data.aws_vpc.default.id
}

resource "aws_vpc_security_group_ingress_rule" "monitor_web" {
  security_group_id = aws_security_group.monitor.id
  description       = "Nagios web interface from the administrator only"
  cidr_ipv4         = var.admin_cidr
  from_port         = 80
  to_port           = 80
  ip_protocol       = "tcp"
}

resource "aws_vpc_security_group_egress_rule" "monitor_all" {
  security_group_id = aws_security_group.monitor.id
  description       = "Outbound traffic for packages, checks, SNS and Systems Manager"
  cidr_ipv4         = "0.0.0.0/0"
  ip_protocol       = "-1"
}

# The application server accepts NRPE (port 5666) only from the Nagios server
resource "aws_vpc_security_group_ingress_rule" "app_nrpe" {
  security_group_id            = aws_security_group.app.id
  description                  = "NRPE from the Nagios server"
  referenced_security_group_id = aws_security_group.monitor.id
  from_port                    = 5666
  to_port                      = 5666
  ip_protocol                  = "tcp"
}

# ---------------------------------------------------------------- IAM
resource "aws_iam_role" "monitor" {
  name               = "${var.project}-monitor"
  assume_role_policy = data.aws_iam_policy_document.ec2_assume.json
}

resource "aws_iam_role_policy_attachment" "monitor_ssm_core" {
  role       = aws_iam_role.monitor.name
  policy_arn = "arn:aws:iam::aws:policy/AmazonSSMManagedInstanceCore"
}

data "aws_iam_policy_document" "monitor_access" {
  statement {
    sid       = "PublishAlerts"
    actions   = ["sns:Publish"]
    resources = [aws_sns_topic.alerts.arn]
  }

  statement {
    sid       = "ReadNagiosPassword"
    actions   = ["ssm:GetParameter"]
    resources = ["arn:aws:ssm:${var.region}:${data.aws_caller_identity.current.account_id}:parameter/${var.project}/nagios_admin_password"]
  }
}

resource "aws_iam_role_policy" "monitor_access" {
  name   = "monitor-access"
  role   = aws_iam_role.monitor.id
  policy = data.aws_iam_policy_document.monitor_access.json
}

resource "aws_iam_instance_profile" "monitor" {
  name = "${var.project}-monitor"
  role = aws_iam_role.monitor.name
}

# ---------------------------------------------------------------- Nagios web login
resource "random_password" "nagios_admin" {
  length      = 16
  special     = false
  min_upper   = 2
  min_lower   = 2
  min_numeric = 2
}

resource "aws_ssm_parameter" "nagios_admin_password" {
  name  = "/${var.project}/nagios_admin_password"
  type  = "SecureString"
  value = random_password.nagios_admin.result
}

# ---------------------------------------------------------------- the Nagios server
locals {
  nagios_config = templatefile("${path.module}/templates/nagios.cfg.tftpl", {
    app_ip      = aws_instance.app.private_ip
    site_domain = local.app_domain
    alert_email = var.alert_email
  })

  nagios_notify = templatefile("${path.module}/templates/notify-sns.sh.tftpl", {
    region    = var.region
    topic_arn = aws_sns_topic.alerts.arn
  })

  nagios_user_data = templatefile("${path.module}/templates/nagios-user-data.sh.tftpl", {
    region     = var.region
    project    = var.project
    config_b64 = base64encode(replace(local.nagios_config, "\r", ""))
    notify_b64 = base64encode(replace(local.nagios_notify, "\r", ""))
  })
}

resource "aws_instance" "monitor" {
  ami                         = data.aws_ssm_parameter.ubuntu_ami.value
  instance_type               = var.monitor_instance_type
  subnet_id                   = data.aws_subnets.default.ids[0]
  vpc_security_group_ids      = [aws_security_group.monitor.id]
  iam_instance_profile        = aws_iam_instance_profile.monitor.name
  associate_public_ip_address = true

  user_data                   = replace(local.nagios_user_data, "\r", "")
  user_data_replace_on_change = true

  metadata_options {
    http_tokens = "required"
  }

  root_block_device {
    volume_size = 20
    volume_type = "gp3"
    encrypted   = true
  }

  tags = {
    Name = "${var.project}-monitor"
  }
}

# The deploy script on the application server reads this to allow only the Nagios server on NRPE
resource "aws_ssm_parameter" "monitor_ip" {
  name  = "/${var.project}/monitor_ip"
  type  = "String"
  value = aws_instance.monitor.private_ip
}

output "monitor_url" {
  value = "http://${aws_instance.monitor.public_ip}/nagios4/"
}

output "monitor_instance_id" {
  value = aws_instance.monitor.id
}