variable "region" {
  description = "AWS region"
  type        = string
  default     = "ap-south-1"
}

variable "project" {
  description = "Name prefix for all resources"
  type        = string
  default     = "water-electricity-tracker"
}

variable "instance_type" {
  description = "EC2 instance type. SQL Server needs at least 4 GiB of RAM."
  type        = string
  default     = "t3.medium"
}

variable "disk_size_gb" {
  description = "Root disk size in GB"
  type        = number
  default     = 30
}

variable "app_timezone" {
  description = "Time zone for the application containers"
  type        = string
  default     = "Asia/Kolkata"
}

variable "github_repo" {
  description = "GitHub repository allowed to deploy, as owner/name"
  type        = string
}

variable "github_owner_id" {
  description = "Numeric ID of the GitHub account that owns the repository"
  type        = string
}

variable "github_repo_id" {
  description = "Numeric ID of the GitHub repository"
  type        = string
}

variable "alert_email" {
  description = "E-mail address for budget and CloudWatch alerts"
  type        = string
}

variable "monthly_budget_usd" {
  description = "Monthly budget in US dollars; you are alerted at 80% and when 100% is forecast"
  type        = number
  default     = 25
}

variable "custom_domain" {
  description = "Your own domain pointing at the server (leave empty to use a free sslip.io name)"
  type        = string
  default     = ""
}