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
public class BudgetsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ICostService _costs;
    private readonly IBudgetService _budgets;

    public BudgetsController(ApplicationDbContext db, ICostService costs, IBudgetService budgets)
    {
        _db = db;
        _costs = costs;
        _budgets = budgets;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private Task<Property?> FindOwnedPropertyAsync(int propertyId) =>
        _db.Properties.FirstOrDefaultAsync(p => p.Id == propertyId && p.OwnerId == UserId);

    private async Task FillProgressAsync(BudgetsViewModel vm)
    {
        var today = DateTime.Today;
        var summary = await _costs.GetMonthlySummaryAsync(UserId, vm.PropertyId, today.Year, today.Month);

        foreach (var row in vm.Rows)
        {
            var s = summary.FirstOrDefault(x => x.Resource == row.Resource);
            row.UsedUnits = s?.Units ?? 0;
            row.UsedCost = s?.Cost;
        }
    }

    public async Task<IActionResult> Index(int propertyId)
    {
        var property = await FindOwnedPropertyAsync(propertyId);
        if (property is null) return NotFound();

        var budgets = await _db.Budgets.Where(b => b.PropertyId == propertyId).ToListAsync();

        var vm = new BudgetsViewModel { PropertyId = propertyId, PropertyName = property.Name };
        foreach (var resource in Enum.GetValues<ResourceType>())
        {
            var budget = budgets.FirstOrDefault(b => b.Resource == resource);
            vm.Rows.Add(new BudgetRowViewModel
            {
                Resource = resource,
                LimitUnits = budget?.MonthlyLimitUnits,
                LimitCost = budget?.MonthlyLimitCost
            });
        }

        await FillProgressAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(BudgetsViewModel vm)
    {
        var property = await FindOwnedPropertyAsync(vm.PropertyId);
        if (property is null) return NotFound();
        vm.PropertyName = property.Name;

        // One row per resource, no more
        if (vm.Rows.Count != Enum.GetValues<ResourceType>().Length ||
            vm.Rows.Select(r => r.Resource).Distinct().Count() != vm.Rows.Count)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await FillProgressAsync(vm);
            return View("Index", vm);
        }

        var existing = await _db.Budgets.Where(b => b.PropertyId == vm.PropertyId).ToListAsync();

        foreach (var row in vm.Rows)
        {
            var budget = existing.FirstOrDefault(b => b.Resource == row.Resource);

            if (row.LimitUnits is null && row.LimitCost is null)
            {
                if (budget is not null) _db.Budgets.Remove(budget);   // no limits = no budget
                continue;
            }

            if (budget is null)
            {
                _db.Budgets.Add(new Budget
                {
                    PropertyId = vm.PropertyId,
                    Resource = row.Resource,
                    MonthlyLimitUnits = row.LimitUnits,
                    MonthlyLimitCost = row.LimitCost
                });
            }
            else
            {
                budget.MonthlyLimitUnits = row.LimitUnits;
                budget.MonthlyLimitCost = row.LimitCost;
            }
        }

        await _db.SaveChangesAsync();

        // A new or changed budget may already be crossed this month
        await _budgets.CheckAsync(UserId, vm.PropertyId);

        TempData["Success"] = "Budgets saved.";
        return RedirectToAction(nameof(Index), new { propertyId = vm.PropertyId });
    }
}