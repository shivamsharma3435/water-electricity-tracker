using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Controllers;

[Authorize]
public class AlertsController : Controller
{
    private readonly ApplicationDbContext _db;

    public AlertsController(ApplicationDbContext db) => _db = db;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Only alerts on the user's own properties
    private IQueryable<UsageAlert> Mine => _db.UsageAlerts.Where(a => a.Property.OwnerId == UserId);

    public async Task<IActionResult> Index()
    {
        var alerts = await Mine
            .Include(a => a.Property)
            .OrderByDescending(a => a.CreatedAt)
            .Take(100)
            .ToListAsync();

        return View(alerts);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id)
    {
        var alert = await Mine.FirstOrDefaultAsync(a => a.Id == id);
        if (alert is null) return NotFound();

        alert.IsRead = true;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        var unread = await Mine.Where(a => !a.IsRead).ToListAsync();
        foreach (var alert in unread) alert.IsRead = true;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var alert = await Mine.FirstOrDefaultAsync(a => a.Id == id);
        if (alert is null) return NotFound();

        _db.UsageAlerts.Remove(alert);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}