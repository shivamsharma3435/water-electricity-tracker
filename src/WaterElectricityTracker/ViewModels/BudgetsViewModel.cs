using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.ViewModels;

public class BudgetRowViewModel
{
    public ResourceType Resource { get; set; }

    [Range(typeof(decimal), "0.0001", "100000000")]
    public decimal? LimitUnits { get; set; }

    [Range(typeof(decimal), "0.01", "100000000")]
    public decimal? LimitCost { get; set; }

    // Display only: this month so far
    [BindNever] public decimal UsedUnits { get; set; }
    [BindNever] public decimal? UsedCost { get; set; }
}

public class BudgetsViewModel
{
    public int PropertyId { get; set; }

    [BindNever] public string? PropertyName { get; set; }

    public List<BudgetRowViewModel> Rows { get; set; } = new();
}