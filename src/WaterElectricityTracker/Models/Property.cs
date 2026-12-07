// Models/Property.cs
namespace WaterElectricityTracker.Models;

public class Property
{
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public string Type { get; set; } = "Home";   // Home, Shop, Office
	public string OwnerId { get; set; } = "";

	public List<MeterReading> Readings { get; set; } = new();
	public List<Budget> Budgets { get; set; } = new();
	public List<UsageAlert> Alerts { get; set; } = new();
}