// ViewModels/PropertyFormViewModel.cs
using System.ComponentModel.DataAnnotations;

namespace WaterElectricityTracker.ViewModels;

public class PropertyFormViewModel
{
    public static readonly string[] Types = { "Home", "Shop", "Office", "Apartment", "Farm", "Warehouse", "Factory", "University", "School","Hospital", "Clinic", "Restaurant", "Other" };

    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required]
    public string Type { get; set; } = "Home";
}