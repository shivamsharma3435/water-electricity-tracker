// Models/MeterReading.cs
namespace WaterElectricityTracker.Models;

public class MeterReading
{
    public int Id { get; set; }
    public int PropertyId { get; set; }
    public Property Property { get; set; } = null!;
    public ResourceType Resource { get; set; }
    public decimal Consumption { get; set; }      // m³ or kWh (normalized)
    public DateTime RecordedAt { get; set; }
    public string? Notes { get; set; }
}