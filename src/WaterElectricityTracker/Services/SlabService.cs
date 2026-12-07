using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public record SlabStatus(decimal UnitsUsed, decimal UnitsToNextSlab, decimal CurrentPrice, decimal NextPrice, string BasisLabel);

public interface ISlabService
{
    // Where this month's usage sits in the tariff; null if there's no tariff or no further slab
    // The caller must already have checked that propertyId belongs to ownerId
    Task<SlabStatus?> GetStatusAsync(string ownerId, int propertyId, ResourceType resource);
}

public class SlabService : ISlabService
{
    private readonly ApplicationDbContext _db;

    public SlabService(ApplicationDbContext db) => _db = db;

    public async Task<SlabStatus?> GetStatusAsync(string ownerId, int propertyId, ResourceType resource)
    {
        var today = DateTime.Today;
        var monthStart = new DateTime(today.Year, today.Month, 1);

        var tariff = await _db.Tariffs
            .Include(t => t.Slabs)
            .Where(t => t.OwnerId == ownerId && t.Resource == resource &&
                        t.EffectiveFrom < monthStart.AddMonths(1))
            .OrderByDescending(t => t.EffectiveFrom)
            .FirstOrDefaultAsync();
        if (tariff is null) return null;

        var units = await _db.MeterReadings
            .Where(r => r.PropertyId == propertyId && r.Resource == resource &&
                        r.RecordedAt >= monthStart && r.RecordedAt < today.AddDays(1))
            .SumAsync(r => (decimal?)r.Consumption) ?? 0m;

        var slabs = tariff.Slabs.OrderBy(s => s.FromUnit).ToList();
        var current = slabs.LastOrDefault(s => s.FromUnit <= units);
        var next = slabs.FirstOrDefault(s => s.FromUnit > units);
        if (current is null || next is null) return null;   // flat tariff, or already in the last slab

        return new SlabStatus(units, next.FromUnit - units, current.PricePerUnit, next.PricePerUnit,
            Pricing.BasisLabel(resource));
    }
}