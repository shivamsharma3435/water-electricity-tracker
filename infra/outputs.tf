output "app_url" {
  description = "Address of the application (after step 7d)"
  value       = "http://${aws_eip.app.public_ip}"
}

output "public_ip" {
  value = aws_eip.app.public_ip
}

output "instance_id" {
  value = aws_instance.app.id
}

output "ecr_repository_url" {
  value = aws_ecr_repository.app.repository_url
}

output "db_password_parameter" {
  value = aws_ssm_parameter.db_password.name
}