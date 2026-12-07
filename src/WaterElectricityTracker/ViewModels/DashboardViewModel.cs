namespace WaterElectricityTracker.ViewModels;

public record PropertyOption(int Id, string Name);

public class DashboardViewModel
{
	public List<PropertyOption> Properties { get; set; } = new();
	public int? SelectedPropertyId { get; set; }
}