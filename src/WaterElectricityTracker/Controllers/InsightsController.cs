using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;
using WaterElectricityTracker.Services;
using WaterElectricityTracker.ViewModels;

namespace WaterElectricityTracker.Controllers;

[Authorize]
public class InsightsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IInsightsService _insights;
    private readonly ISlabService _slabs;

    public InsightsController(ApplicationDbContext db, IInsightsService insights, ISlabService slabs)
    {
        _db = db;
        _insights = insights;
        _slabs = slabs;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index(int? propertyId, ResourceType resource = ResourceType.Electricity,
        string? month = null, int days = 30)
    {
        // The property is picked from the user's own list, so it is always owned by them
        var properties = await _db.Properties
            .Where(p => p.OwnerId == UserId)
            .OrderBy(p => p.Name)
            .Select(p => new PropertyOption(p.Id, p.Name))
            .ToListAsync();

        var selected = properties.FirstOrDefault(p => p.Id == propertyId) ?? properties.FirstOrDefault();

        var thisMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var monthStart = DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed)
            ? parsed
            : thisMonth;
        if (monthStart > thisMonth) monthStart = thisMonth;

        if (days is not (7 or 30 or 90)) days = 30;

        var vm = new InsightsViewModel
        {
            Properties = properties,
            SelectedPropertyId = selected?.Id,
            Resource = resource,
            Month = monthStart,
            Days = days
        };

        if (selected is not null)
        {
            vm.Comparison = await _insights.CompareAsync(UserId, selected.Id, resource, monthStart);
            vm.PeakHours = await _insights.GetPeakHoursAsync(selected.Id, resource, days);

            // Recommendations describe the present, so they only apply to the current month
            if (vm.Comparison.IsPartialMonth)
            {
                var slab = await _slabs.GetStatusAsync(UserId, selected.Id, resource);
                vm.Recommendations = RecommendationEngine.Generate(
                    new RecommendationInput(resource, vm.Comparison, vm.PeakHours, slab, days));
            }
        }

        return View(vm);
    }
}