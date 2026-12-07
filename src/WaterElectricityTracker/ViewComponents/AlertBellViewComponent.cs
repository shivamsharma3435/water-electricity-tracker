using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;

namespace WaterElectricityTracker.ViewComponents;

public class AlertBellViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _db;

    public AlertBellViewComponent(ApplicationDbContext db) => _db = db;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.Identity?.IsAuthenticated != true)
            return Content(string.Empty);

        var userId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        var unread = await _db.UsageAlerts.CountAsync(a => !a.IsRead && a.Property.OwnerId == userId);

        return View(unread);
    }
}