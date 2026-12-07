// ViewModels/ReadingImportViewModel.cs
using WaterElectricityTracker.Services;

namespace WaterElectricityTracker.ViewModels;

public class ReadingImportViewModel
{
    public int PropertyId { get; set; }
    public string PropertyName { get; set; } = "";
    public CsvImportResult? Result { get; set; }
}