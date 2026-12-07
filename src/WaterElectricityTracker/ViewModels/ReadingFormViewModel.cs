using System.ComponentModel.DataAnnotations;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.ViewModels;

public class ReadingFormViewModel
{
    public int PropertyId { get; set; }
    public string? PropertyName { get; set; }

    [Required]
    public ResourceType Resource { get; set; } = ResourceType.Electricity;

    [Required, Range(typeof(decimal), "0.0001", "1000000")]
    public decimal? Value { get; set; }

    [Required, Display(Name = "Date and time")]
    public DateTime? RecordedAt { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}