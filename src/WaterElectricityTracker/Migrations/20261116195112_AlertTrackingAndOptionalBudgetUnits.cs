using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WaterElectricityTracker.Migrations
{
    /// <inheritdoc />
    public partial class AlertTrackingAndOptionalBudgetUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PeriodKey",
                table: "UsageAlerts",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Resource",
                table: "UsageAlerts",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "MonthlyLimitUnits",
                table: "Budgets",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.CreateIndex(
                name: "IX_UsageAlerts_PropertyId_Resource_Type_PeriodKey",
                table: "UsageAlerts",
                columns: new[] { "PropertyId", "Resource", "Type", "PeriodKey" },
                unique: true,
                filter: "[PeriodKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UsageAlerts_PropertyId_Resource_Type_PeriodKey",
                table: "UsageAlerts");

            migrationBuilder.DropColumn(
                name: "PeriodKey",
                table: "UsageAlerts");

            migrationBuilder.DropColumn(
                name: "Resource",
                table: "UsageAlerts");

            migrationBuilder.AlterColumn<decimal>(
                name: "MonthlyLimitUnits",
                table: "Budgets",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);
        }
    }
}
