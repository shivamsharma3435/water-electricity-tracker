// ViewModels/PropertyListItemViewModel.cs
namespace WaterElectricityTracker.ViewModels;

public class PropertyListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public int ReadingCount { get; set; }
}