using System.Globalization;
using WaterElectricityTracker.Models;
using WaterElectricityTracker.Services;

namespace WaterElectricityTracker.ViewModels;

public class InsightsViewModel
{
    public List<PropertyOption> Properties { get; set; } = new();   // PropertyOption is in DashboardViewModel.cs
    public int? SelectedPropertyId { get; set; }
    public ResourceType Resource { get; set; } = ResourceType.Electricity;

    public DateTime Month { get; set; }
    public string MonthText => Month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public string MaxMonthText => DateTime.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public int Days { get; set; } = 30;

    public ComparisonData? Comparison { get; set; }
    public PeakHourData? PeakHours { get; set; }
    public List<Recommendation> Recommendations { get; set; } = new();
}