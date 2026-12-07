using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WaterElectricityTracker.Data;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public record SeriesReading(int Id, DateTime At, decimal Value);
public record Anomaly(int ReadingId, DateTime At, decimal Value, decimal Mean);

// Pure logic, no database: easy to unit test
public static class AnomalyRule
{
    public const int Window = 30;        // previous readings used as the baseline
    public const int MinHistory = 10;    // no judgement with less history than this
    public const decimal Sigmas = 2m;

    public static List<Anomaly> Find(IReadOnlyList<SeriesReading> chronological, ISet<int> candidateIds)
    {
        var found = new List<Anomaly>();

        for (var i = 0; i < chronological.Count; i++)
        {
            if (!candidateIds.Contains(chronological[i].Id)) continue;

            var start = Math.Max(0, i - Window);
            var count = i - start;
            if (count < MinHistory) continue;

            var window = chronological.Skip(start).Take(count).Select(r => r.Value).ToList();
            var mean = window.Average();
            var variance = window.Average(v => (v - mean) * (v - mean));
            var std = (decimal)Math.Sqrt((double)variance);

            // The floor keeps near-constant history from flagging tiny increases
            var threshold = mean + Sigmas * Math.Max(std, 0.1m * mean);

            if (chronological[i].Value > threshold)
                found.Add(new Anomaly(chronological[i].Id, chronological[i].At, chronological[i].Value, mean));
        }

        return found;
    }
}

public interface IAnomalyDetector
{
    // Call after the readings have been saved (they need their Ids)
    Task DetectAsync(int propertyId, IReadOnlyCollection<MeterReading> addedReadings);
}

public class AnomalyDetector : IAnomalyDetector
{
    private const int RecentDays = 14;        // older readings are history, not news
    private const int MaxAlertsPerRun = 10;

    private readonly ApplicationDbContext _db;

    public AnomalyDetector(ApplicationDbContext db) => _db = db;

    public async Task DetectAsync(int propertyId, IReadOnlyCollection<MeterReading> addedReadings)
    {
        var cutoff = DateTime.Today.AddDays(-RecentDays);
        var anomalies = new List<(ResourceType Resource, Anomaly Found)>();

        foreach (var group in addedReadings.GroupBy(r => r.Resource))
        {
            var resource = group.Key;
            var candidates = group.Where(r => r.RecordedAt >= cutoff).ToList();
            if (candidates.Count == 0) continue;

            var minAt = candidates.Min(r => r.RecordedAt);

            // The 30 readings before the first candidate, plus everything from there on
            var before = await _db.MeterReadings
                .Where(r => r.PropertyId == propertyId && r.Resource == resource && r.RecordedAt < minAt)
                .OrderByDescending(r => r.RecordedAt)
                .Take(AnomalyRule.Window)
                .Select(r => new { r.Id, r.RecordedAt, r.Consumption })
                .ToListAsync();

            var fromMin = await _db.MeterReadings
                .Where(r => r.PropertyId == propertyId && r.Resource == resource && r.RecordedAt >= minAt)
                .Select(r => new { r.Id, r.RecordedAt, r.Consumption })
                .ToListAsync();

            var series = before.Concat(fromMin)
                .Select(r => new SeriesReading(r.Id, r.RecordedAt, r.Consumption))
                .OrderBy(r => r.At).ThenBy(r => r.Id)
                .ToList();

            var ids = candidates.Select(r => r.Id).ToHashSet();
            foreach (var anomaly in AnomalyRule.Find(series, ids))
                anomalies.Add((resource, anomaly));
        }

        if (anomalies.Count == 0) return;

        var now = DateTime.Now;
        foreach (var (resource, found) in anomalies.OrderByDescending(x => x.Found.At).Take(MaxAlertsPerRun))
        {
            var unit = UnitConverter.StandardUnitLabel(resource);
            _db.UsageAlerts.Add(new UsageAlert
            {
                PropertyId = propertyId,
                Type = "Anomaly",
                Resource = resource,
                CreatedAt = now,
                Message = $"Unusually high {resource.ToString().ToLowerInvariant()} reading on " +
                          $"{found.At.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture)}: " +
                          $"{Format(found.Value)} {unit} (recent average {Format(found.Mean)} {unit})."
            });
        }

        if (anomalies.Count > MaxAlertsPerRun)
        {
            _db.UsageAlerts.Add(new UsageAlert
            {
                PropertyId = propertyId,
                Type = "Anomaly",
                CreatedAt = now,
                Message = $"{anomalies.Count - MaxAlertsPerRun} more unusual readings were found. " +
                          "Review the readings list for this property."
            });
        }

        await _db.SaveChangesAsync();
    }

    private static string Format(decimal value) => value.ToString("#,##0.##", CultureInfo.InvariantCulture);
}