using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public enum DashboardPeriod { Daily, Weekly, Monthly }

public class DashboardData
{
	public string Resource { get; set; } = "";
	public string Unit { get; set; } = "";
	public string Period { get; set; } = "";

	public List<string> Labels { get; set; } = new();
	public List<decimal> Consumption { get; set; } = new();

	public List<string> CostLabels { get; set; } = new();
	public List<decimal?> Cost { get; set; } = new();
	public List<string> MonthsWithoutTariff { get; set; } = new();

	public bool HasData { get; set; }
	public decimal TotalUnits { get; set; }
	public decimal? TotalCost { get; set; }
	public decimal AveragePerDay { get; set; }
	public string? PeakLabel { get; set; }
	public decimal PeakValue { get; set; }
}

public interface IDashboardService
{
	// The caller must already have checked that propertyId belongs to ownerId
	Task<DashboardData> GetAsync(string ownerId, int propertyId, ResourceType resource,
		DashboardPeriod period, int months);
}

public class DashboardService : IDashboardService
{
	private readonly ApplicationDbContext _db;
	private readonly ICostCalculator _calculator;

	public DashboardService(ApplicationDbContext db, ICostCalculator calculator)
	{
		_db = db;
		_calculator = calculator;
	}

	public async Task<DashboardData> GetAsync(string ownerId, int propertyId, ResourceType resource,
		DashboardPeriod period, int months)
	{
		var today = DateTime.Today;
		var from = new DateTime(today.Year, today.Month, 1).AddMonths(-(months - 1));
		var firstBucket = BucketStart(from, period);   // a weekly bucket can start before 'from'
		var endExclusive = today.AddDays(1);

		var rows = await _db.MeterReadings
			.Where(r => r.PropertyId == propertyId && r.Resource == resource &&
						r.RecordedAt >= firstBucket && r.RecordedAt < endExclusive)
			.Select(r => new { r.RecordedAt, r.Consumption })
			.ToListAsync();

		var inRange = rows.Where(r => r.RecordedAt >= from).ToList();

		var data = new DashboardData
		{
			Resource = resource.ToString(),
			Unit = UnitConverter.StandardUnitLabel(resource),
			Period = period.ToString(),
			HasData = inRange.Count > 0,
			TotalUnits = inRange.Sum(r => r.Consumption)
		};

		// Consumption chart: one bucket per day / week / month, gaps filled with zero
		var bucketTotals = rows
			.GroupBy(r => BucketStart(r.RecordedAt, period))
			.ToDictionary(g => g.Key, g => g.Sum(r => r.Consumption));

		for (var b = firstBucket; b <= today; b = NextBucket(b, period))
		{
			data.Labels.Add(Label(b, period));
			data.Consumption.Add(bucketTotals.GetValueOrDefault(b));
		}

		var days = (today - from).Days + 1;
		data.AveragePerDay = data.TotalUnits / days;

		if (data.HasData)
		{
			var max = data.Consumption.Max();
			data.PeakValue = max;
			data.PeakLabel = data.Labels[data.Consumption.IndexOf(max)];
		}

		// Cost chart: always per calendar month, priced like the Readings page summary
		var tariffs = await _db.Tariffs
			.Include(t => t.Slabs)
			.Where(t => t.OwnerId == ownerId && t.Resource == resource)
			.OrderByDescending(t => t.EffectiveFrom)
			.ToListAsync();

		var monthTotals = inRange
			.GroupBy(r => new DateTime(r.RecordedAt.Year, r.RecordedAt.Month, 1))
			.ToDictionary(g => g.Key, g => g.Sum(r => r.Consumption));

		for (var m = from; m <= today; m = m.AddMonths(1))
		{
			var label = Label(m, DashboardPeriod.Monthly);
			data.CostLabels.Add(label);

			var tariff = tariffs.FirstOrDefault(t => t.EffectiveFrom < m.AddMonths(1));
			if (tariff is null)
			{
				data.Cost.Add(null);
				data.MonthsWithoutTariff.Add(label);
				continue;
			}

			var cost = _calculator.Calculate(
				monthTotals.GetValueOrDefault(m), tariff.Slabs, Pricing.Basis(resource));
			data.Cost.Add(cost);
			data.TotalCost = (data.TotalCost ?? 0) + cost;
		}

		return data;
	}

	private static DateTime BucketStart(DateTime date, DashboardPeriod period) => period switch
	{
		DashboardPeriod.Weekly => date.Date.AddDays(-(((int)date.DayOfWeek + 6) % 7)),   // weeks start on Monday
		DashboardPeriod.Monthly => new DateTime(date.Year, date.Month, 1),
		_ => date.Date
	};

	private static DateTime NextBucket(DateTime start, DashboardPeriod period) => period switch
	{
		DashboardPeriod.Weekly => start.AddDays(7),
		DashboardPeriod.Monthly => start.AddMonths(1),
		_ => start.AddDays(1)
	};

	private static string Label(DateTime start, DashboardPeriod period) => period switch
	{
		DashboardPeriod.Monthly => start.ToString("MMM yyyy", CultureInfo.InvariantCulture),
		DashboardPeriod.Weekly => "Week of " + start.ToString("dd MMM", CultureInfo.InvariantCulture),
		_ => start.ToString("dd MMM", CultureInfo.InvariantCulture)
	};
}