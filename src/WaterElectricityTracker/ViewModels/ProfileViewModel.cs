using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace WaterElectricityTracker.ViewModels;

public class ProfileViewModel
{
    [Required, StringLength(50), Display(Name = "Your name")]
    public string DisplayName { get; set; } = "";

    [BindNever]
    public string? Email { get; set; }
}