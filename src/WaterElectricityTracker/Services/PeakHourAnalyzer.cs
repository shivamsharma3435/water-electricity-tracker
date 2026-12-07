namespace WaterElectricityTracker.Services;

public record ReadingPoint(DateTime At, decimal Value);

public record DayPartShare(string Name, string Hours, decimal Percent);

public class PeakHourData
{
	public bool HasTimeOfDayData { get; set; }
	public int ReadingCount { get; set; }
	public List<decimal> HourlyAverages { get; set; } = new();   // always 24 entries, index = hour of day
	public int? PeakHour { get; set; }
	public int? QuietestHour { get; set; }
	public decimal PeakShare { get; set; }                       // % of daily usage in the peak hour
	public List<DayPartShare> DayParts { get; set; } = new();
}

public static class PeakHourAnalyzer
{
	private static readonly (string Name, string Hours, int From, int To)[] Parts =
	{
		("Night", "00-06", 0, 6),
		("Morning", "06-12", 6, 12),
		("Afternoon", "12-18", 12, 18),
		("Evening", "18-24", 18, 24)
	};

	public static PeakHourData Analyze(IEnumerable<ReadingPoint> points)
	{
		var list = points.ToList();
		var data = new PeakHourData
		{
			ReadingCount = list.Count,
			HourlyAverages = Enumerable.Repeat(0m, 24).ToList()
		};

		if (list.Count == 0) return data;

		// Date-only readings are stored at 00:00, so they say nothing about the time of day
		var atMidnight = list.Count(p => p.At.TimeOfDay == TimeSpan.Zero);
		if (atMidnight >= list.Count * 0.8) return data;

		data.HasTimeOfDayData = true;

		// Total per (date, hour), then the average of those totals for each hour of day
		var perHour = list
			.GroupBy(p => (p.At.Date, p.At.Hour))
			.Select(g => (Hour: g.Key.Hour, Total: g.Sum(p => p.Value)))
			.GroupBy(x => x.Hour)
			.ToDictionary(g => g.Key, g => g.Average(x => x.Total));

		for (var h = 0; h < 24; h++)
			data.HourlyAverages[h] = perHour.GetValueOrDefault(h);

		var peak = perHour.MaxBy(kv => kv.Value);
		data.PeakHour = peak.Key;
		if (perHour.Count > 1)
			data.QuietestHour = perHour.MinBy(kv => kv.Value).Key;

		var total = data.HourlyAverages.Sum();
		if (total > 0)
		{
			data.PeakShare = Math.Round(peak.Value / total * 100m, 1);

			foreach (var part in Parts)
			{
				var sum = data.HourlyAverages.Skip(part.From).Take(part.To - part.From).Sum();
				data.DayParts.Add(new DayPartShare(part.Name, part.Hours, Math.Round(sum / total * 100m, 1)));
			}
		}

		return data;
	}
}