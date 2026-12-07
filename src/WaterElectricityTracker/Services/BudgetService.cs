using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public interface IBudgetService
{
    // Checks this month's usage and cost against the property's budgets and raises alerts
    Task CheckAsync(string ownerId, int propertyId);
}

public class BudgetService : IBudgetService
{
    private const decimal WarningPercent = 80m;
    private const decimal ExceededPercent = 100m;

    private readonly ApplicationDbContext _db;
    private readonly ICostService _costs;

    public BudgetService(ApplicationDbContext db, ICostService costs)
    {
        _db = db;
        _costs = costs;
    }

    public async Task CheckAsync(string ownerId, int propertyId)
    {
        var budgets = await _db.Budgets.Where(b => b.PropertyId == propertyId).ToListAsync();
        if (budgets.Count == 0) return;

        var today = DateTime.Today;
        var period = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var summary = await _costs.GetMonthlySummaryAsync(ownerId, propertyId, today.Year, today.Month);

        foreach (var budget in budgets)
        {
            var used = summary.First(s => s.Resource == budget.Resource);
            var unit = UnitConverter.StandardUnitLabel(budget.Resource);

            decimal? unitsPct = budget.MonthlyLimitUnits is > 0
                ? used.Units / budget.MonthlyLimitUnits.Value * 100m
                : null;

            decimal? costPct = budget.MonthlyLimitCost is > 0 && used.Cost is decimal cost
                ? cost / budget.MonthlyLimitCost.Value * 100m
                : null;

            var worstPct = Math.Max(unitsPct ?? 0m, costPct ?? 0m);
            string? type = worstPct >= ExceededPercent ? "BudgetExceeded"
                         : worstPct >= WarningPercent ? "BudgetWarning"
                         : null;
            if (type is null) continue;

            var alreadySent = await _db.UsageAlerts.AnyAsync(a =>
                a.PropertyId == propertyId && a.Resource == budget.Resource &&
                a.Type == type && a.PeriodKey == period);
            if (alreadySent) continue;

            var costIsWorst = (costPct ?? -1m) > (unitsPct ?? -1m);
            var metric = costIsWorst ? "cost" : "usage";
            var figures = costIsWorst
                ? $"{Pricing.Money(used.Cost!.Value)} of {Pricing.Money(budget.MonthlyLimitCost!.Value)}"
                : $"{Format(used.Units)} of {Format(budget.MonthlyLimitUnits!.Value)} {unit}";

            var message = type == "BudgetExceeded"
                ? $"{budget.Resource} {metric} has exceeded your monthly limit ({figures})."
                : $"{budget.Resource} {metric} has reached {Math.Floor(worstPct)}% of your monthly limit ({figures}).";

            _db.UsageAlerts.Add(new UsageAlert
            {
                PropertyId = propertyId,
                Type = type,
                Resource = budget.Resource,
                PeriodKey = period,
                CreatedAt = DateTime.Now,
                Message = message
            });
        }

        await _db.SaveChangesAsync();
    }

    private static string Format(decimal value) => value.ToString("#,##0.##", CultureInfo.InvariantCulture);
}