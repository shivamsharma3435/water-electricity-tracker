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
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IDashboardService _dashboard;

    public DashboardController(ApplicationDbContext db, IDashboardService dashboard)
    {
        _db = db;
        _dashboard = dashboard;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index(int? propertyId)
    {
        var properties = await _db.Properties
            .Where(p => p.OwnerId == UserId)
            .OrderBy(p => p.Name)
            .Select(p => new PropertyOption(p.Id, p.Name))
            .ToListAsync();

        var selected = properties.FirstOrDefault(p => p.Id == propertyId) ?? properties.FirstOrDefault();

        return View(new DashboardViewModel
        {
            Properties = properties,
            SelectedPropertyId = selected?.Id
        });
    }

    // JSON for the charts: /Dashboard/Data?propertyId=1&resource=Water&period=Daily&months=3
    public async Task<IActionResult> Data(int propertyId, ResourceType resource,
        DashboardPeriod period = DashboardPeriod.Daily, int months = 3)
    {
        var owned = await _db.Properties.AnyAsync(p => p.Id == propertyId && p.OwnerId == UserId);
        if (!owned) return NotFound();

        if (months is not (1 or 3 or 6 or 12)) months = 3;

        return Json(await _dashboard.GetAsync(UserId, propertyId, resource, period, months));
    }
}