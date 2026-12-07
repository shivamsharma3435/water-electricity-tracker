using System.Globalization;
using WaterElectricityTracker.Models;
using WaterElectricityTracker.Services;

namespace WaterElectricityTracker.ViewModels;

public class ReadingListViewModel
{
    public int PropertyId { get; set; }
    public string PropertyName { get; set; } = "";
    public ResourceType? Filter { get; set; }
    public List<MeterReading> Items { get; set; } = new();
    public int Page { get; set; }
    public int TotalPages { get; set; }
    public int TotalCount { get; set; }

    public DateTime Month { get; set; }
    public string MonthText => Month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public List<ResourceCostSummary> CostSummary { get; set; } = new();
}