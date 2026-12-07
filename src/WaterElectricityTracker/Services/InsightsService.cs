using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public record PeriodTotal(string Label, decimal Units, decimal? Cost);

public class ComparisonData
{
    public string Resource { get; set; } = "";
    public string Unit { get; set; } = "";
    public bool IsPartialMonth { get; set; }

    public PeriodTotal Current { get; set; } = null!;
    public PeriodTotal PreviousMonth { get; set; } = null!;
    public PeriodTotal PreviousYear { get; set; } = null!;

    // Percent change of the selected period vs the earlier one; null when there's nothing to compare with
    public decimal? MonthChangePercent { get; set; }
    public decimal? YearChangePercent { get; set; }
    public decimal? MonthCostChangePercent { get; set; }
    public decimal? YearCostChangePercent { get; set; }
}

public interface IInsightsService
{
    // The caller must already have checked that propertyId belongs to ownerId
    Task<ComparisonData> CompareAsync(string ownerId, int propertyId, ResourceType resource, DateTime month);
    Task<PeakHourData> GetPeakHoursAsync(int propertyId, ResourceType resource, int days);
}

public class InsightsService : IInsightsService
{
    private readonly ApplicationDbContext _db;
    private readonly ICostCalculator _calculator;

    public InsightsService(ApplicationDbContext db, ICostCalculator calculator)
    {
        _db = db;
        _calculator = calculator;
    }

    public async Task<ComparisonData> CompareAsync(string ownerId, int propertyId, ResourceType resource, DateTime month)
    {
        var today = DateTime.Today;
        var thisMonth = new DateTime(today.Year, today.Month, 1);
        var selected = new DateTime(month.Year, month.Month, 1);
        if (selected > thisMonth) selected = thisMonth;

        // The current month is compared day-for-day (month to date); completed months in full
        var isPartial = selected == thisMonth;
        var dayLimit = isPartial ? today.Day : DateTime.DaysInMonth(selected.Year, selected.Month);

        var tariffs = await _db.Tariffs
            .Include(t => t.Slabs)
            .Where(t => t.OwnerId == ownerId && t.Resource == resource)
            .OrderByDescending(t => t.EffectiveFrom)
            .ToListAsync();

        async Task<PeriodTotal> TotalFor(DateTime monthStart)
        {
            var days = Math.Min(dayLimit, DateTime.DaysInMonth(monthStart.Year, monthStart.Month));
            var end = monthStart.AddDays(days);   // exclusive

            var units = await _db.MeterReadings
                .Where(r => r.PropertyId == propertyId && r.Resource == resource &&
                            r.RecordedAt >= monthStart && r.RecordedAt < end)
                .SumAsync(r => (decimal?)r.Consumption) ?? 0m;

            // Slab pricing only makes sense on a whole month's usage
            decimal? cost = null;
            if (!isPartial)
            {
                var tariff = tariffs.FirstOrDefault(t => t.EffectiveFrom < monthStart.AddMonths(1));
                if (tariff is not null)
                    cost = _calculator.Calculate(units, tariff.Slabs, Pricing.Basis(resource));
            }

            var monthText = monthStart.ToString("MMM yyyy", CultureInfo.InvariantCulture);
            return new PeriodTotal(isPartial ? $"1-{days} {monthText}" : monthText, units, cost);
        }

        var current = await TotalFor(selected);
        var previousMonth = await TotalFor(selected.AddMonths(-1));
        var previousYear = await TotalFor(selected.AddYears(-1));

        return new ComparisonData
        {
            Resource = resource.ToString(),
            Unit = UnitConverter.StandardUnitLabel(resource),
            IsPartialMonth = isPartial,
            Current = current,
            PreviousMonth = previousMonth,
            PreviousYear = previousYear,
            MonthChangePercent = PercentChange(current.Units, previousMonth.Units),
            YearChangePercent = PercentChange(current.Units, previousYear.Units),
            MonthCostChangePercent = PercentChange(current.Cost, previousMonth.Cost),
            YearCostChangePercent = PercentChange(current.Cost, previousYear.Cost)
        };
    }

    public async Task<PeakHourData> GetPeakHoursAsync(int propertyId, ResourceType resource, int days)
    {
        var from = DateTime.Today.AddDays(-(days - 1));
        var endExclusive = DateTime.Today.AddDays(1);

        var rows = await _db.MeterReadings
            .Where(r => r.PropertyId == propertyId && r.Resource == resource &&
                        r.RecordedAt >= from && r.RecordedAt < endExclusive)
            .Select(r => new { r.RecordedAt, r.Consumption })
            .ToListAsync();

        return PeakHourAnalyzer.Analyze(rows.Select(r => new ReadingPoint(r.RecordedAt, r.Consumption)));
    }

    private static decimal? PercentChange(decimal current, decimal previous) =>
        previous > 0 ? Math.Round((current - previous) / previous * 100m, 1) : null;

    private static decimal? PercentChange(decimal? current, decimal? previous) =>
        current.HasValue && previous.HasValue ? PercentChange(current.Value, previous.Value) : null;
}