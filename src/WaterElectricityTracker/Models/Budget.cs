// Models/Budget.cs
namespace WaterElectricityTracker.Models;

public class Budget
{
    public int Id { get; set; }
    public int PropertyId { get; set; }
    public ResourceType Resource { get; set; }
    public decimal? MonthlyLimitUnits { get; set; }
    public decimal? MonthlyLimitCost { get; set; }
}