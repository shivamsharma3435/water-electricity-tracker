// Services/CostService.cs
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public class CostService : ICostService
{
    private readonly ApplicationDbContext _db;
    private readonly ICostCalculator _calculator;

    public CostService(ApplicationDbContext db, ICostCalculator calculator)
    {
        _db = db;
        _calculator = calculator;
    }

    // The caller must already have checked that propertyId belongs to ownerId
    public async Task<List<ResourceCostSummary>> GetMonthlySummaryAsync(
        string ownerId, int propertyId, int year, int month)
    {
        var start = new DateTime(year, month, 1);
        var end = start.AddMonths(1);   // exclusive

        var totals = await _db.MeterReadings
            .Where(r => r.PropertyId == propertyId && r.RecordedAt >= start && r.RecordedAt < end)
            .GroupBy(r => r.Resource)
            .Select(g => new { Resource = g.Key, Units = g.Sum(r => r.Consumption) })
            .ToListAsync();

        var results = new List<ResourceCostSummary>();
        foreach (var resource in Enum.GetValues<ResourceType>())
        {
            var units = totals.FirstOrDefault(t => t.Resource == resource)?.Units ?? 0;

            var tariff = await _db.Tariffs
                .Include(t => t.Slabs)
                .Where(t => t.OwnerId == ownerId && t.Resource == resource && t.EffectiveFrom < end)
                .OrderByDescending(t => t.EffectiveFrom)
                .FirstOrDefaultAsync();

            decimal? cost = tariff is null
                ? null
                : _calculator.Calculate(units, tariff.Slabs, Pricing.Basis(resource));

            results.Add(new ResourceCostSummary(resource, units, cost, tariff?.EffectiveFrom));
        }

        return results;
    }
}