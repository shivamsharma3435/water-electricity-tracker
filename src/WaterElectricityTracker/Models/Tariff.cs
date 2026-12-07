// Models/Tariff.cs
namespace WaterElectricityTracker.Models;

public class Tariff
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public ResourceType Resource { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public List<TariffSlab> Slabs { get; set; } = new();
}

public class TariffSlab
{
    public int Id { get; set; }
    public int TariffId { get; set; }
    public decimal FromUnit { get; set; }
    public decimal? ToUnit { get; set; }          // null = no upper limit
    public decimal PricePerUnit { get; set; }
}