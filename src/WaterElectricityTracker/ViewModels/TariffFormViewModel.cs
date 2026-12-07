// ViewModels/TariffFormViewModel.cs
using System.ComponentModel.DataAnnotations;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.ViewModels;

public class TariffSlabRow
{
    [Range(typeof(decimal), "0.0001", "100000000")]
    public decimal? UpTo { get; set; }       // blank on the last slab = no upper limit

    [Range(typeof(decimal), "0", "1000000")]
    public decimal? Price { get; set; }
}

public class TariffFormViewModel
{
    public const int MaxSlabs = 6;

    public int Id { get; set; }

    [Required]
    public ResourceType Resource { get; set; } = ResourceType.Electricity;

    [Required, Display(Name = "Effective from")]
    public DateTime? EffectiveFrom { get; set; }

    public List<TariffSlabRow> Slabs { get; set; } = new();
}