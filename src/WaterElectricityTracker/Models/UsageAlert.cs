namespace WaterElectricityTracker.Models;

public class UsageAlert
{
    public int Id { get; set; }
    public int PropertyId { get; set; }
    public Property Property { get; set; } = null!;
    public string Type { get; set; } = "";        // Anomaly, BudgetWarning, BudgetExceeded
    public ResourceType? Resource { get; set; }
    public string? PeriodKey { get; set; }        // e.g. "2026-11" for budget alerts
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool IsRead { get; set; }
}