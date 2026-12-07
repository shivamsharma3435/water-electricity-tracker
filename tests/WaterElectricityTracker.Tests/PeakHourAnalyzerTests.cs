using WaterElectricityTracker.Services;
using Xunit;

namespace WaterElectricityTracker.Tests;

public class PeakHourAnalyzerTests
{
    private static ReadingPoint P(int day, int hour, decimal value, int minute = 0) =>
        new(new DateTime(2026, 11, day, hour, minute, 0), value);

    // Two days of hourly readings: 1 per hour, except 5 at 19:00 and 0.2 at 03:00
    private static List<ReadingPoint> TwoDaysHourly()
    {
        var list = new List<ReadingPoint>();
        foreach (var day in new[] { 1, 2 })
            for (var hour = 0; hour < 24; hour++)
                list.Add(P(day, hour, hour == 19 ? 5m : hour == 3 ? 0.2m : 1m));
        return list;
    }

    [Fact]
    public void No_readings_means_no_data()
    {
        var result = PeakHourAnalyzer.Analyze(Array.Empty<ReadingPoint>());

        Assert.False(result.HasTimeOfDayData);
        Assert.Equal(0, result.ReadingCount);
        Assert.Equal(24, result.HourlyAverages.Count);
    }

    [Fact]
    public void Date_only_readings_have_no_time_of_day_information()
    {
        var points = Enumerable.Range(1, 10).Select(d => P(d, 0, 5m)).ToList();   // all at 00:00

        var result = PeakHourAnalyzer.Analyze(points);

        Assert.False(result.HasTimeOfDayData);
        Assert.Equal(10, result.ReadingCount);
        Assert.Null(result.PeakHour);
    }

    [Fact]
    public void Finds_the_peak_and_quietest_hours()
    {
        var result = PeakHourAnalyzer.Analyze(TwoDaysHourly());

        Assert.True(result.HasTimeOfDayData);
        Assert.Equal(19, result.PeakHour);
        Assert.Equal(3, result.QuietestHour);
        Assert.Equal(5m, result.HourlyAverages[19]);
        Assert.Equal(0.2m, result.HourlyAverages[3]);
        Assert.Equal(18.4m, result.PeakShare);   // 5 / 27.2
    }

    [Fact]
    public void Hour_average_is_taken_across_days()
    {
        var result = PeakHourAnalyzer.Analyze(new[] { P(1, 8, 2m), P(2, 8, 4m) });

        Assert.Equal(3m, result.HourlyAverages[8]);
    }

    [Fact]
    public void Readings_in_the_same_hour_are_summed_before_averaging()
    {
        var result = PeakHourAnalyzer.Analyze(new[] { P(1, 8, 1m, minute: 10), P(1, 8, 2m, minute: 40) });

        Assert.Equal(3m, result.HourlyAverages[8]);
    }

    [Fact]
    public void Day_parts_add_up_to_about_100_percent_and_evening_is_largest_here()
    {
        var result = PeakHourAnalyzer.Analyze(TwoDaysHourly());

        Assert.Equal(4, result.DayParts.Count);
        Assert.InRange(result.DayParts.Sum(p => p.Percent), 99.5m, 100.5m);
        Assert.Equal("Evening", result.DayParts.MaxBy(p => p.Percent)!.Name);
    }
}