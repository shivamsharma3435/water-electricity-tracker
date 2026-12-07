using WaterElectricityTracker.Services;
using Xunit;

namespace WaterElectricityTracker.Tests;

public class AnomalyRuleTests
{
    private const int NewId = 999;
    private static readonly ISet<int> Candidates = new HashSet<int> { NewId };
    private static readonly DateTime Start = new(2026, 11, 1);

    // 'count' readings with the same value, one per hour, ids 1..count
    private static List<SeriesReading> Flat(int count, decimal value) =>
        Enumerable.Range(1, count)
            .Select(i => new SeriesReading(i, Start.AddHours(i), value))
            .ToList();

    private static List<SeriesReading> WithNew(List<SeriesReading> history, decimal value)
    {
        var list = new List<SeriesReading>(history)
        {
            new(NewId, Start.AddHours(history.Count + 1), value)
        };
        return list;
    }

    [Fact]
    public void No_judgement_with_less_than_10_earlier_readings()
    {
        var series = WithNew(Flat(9, 10m), 100m);

        Assert.Empty(AnomalyRule.Find(series, Candidates));
    }

    [Fact]
    public void Flat_history_threshold_is_mean_plus_two_times_the_10_percent_floor()
    {
        // mean 10, standard deviation 0, floor 1.0 -> threshold 10 + 2 * 1.0 = 12
        Assert.Empty(AnomalyRule.Find(WithNew(Flat(30, 10m), 12m), Candidates));

        var found = Assert.Single(AnomalyRule.Find(WithNew(Flat(30, 10m), 12.1m), Candidates));
        Assert.Equal(NewId, found.ReadingId);
        Assert.Equal(10m, found.Mean);
        Assert.Equal(12.1m, found.Value);
    }

    [Fact]
    public void Low_readings_are_never_flagged()
    {
        Assert.Empty(AnomalyRule.Find(WithNew(Flat(30, 10m), 1m), Candidates));
    }

    [Fact]
    public void Only_candidate_readings_are_judged()
    {
        var series = Flat(30, 10m);
        series.Add(new SeriesReading(998, Start.AddHours(31), 100m));   // very high, but not a candidate

        Assert.Empty(AnomalyRule.Find(series, Candidates));
    }

    [Fact]
    public void Baseline_is_only_the_30_readings_before_the_new_one()
    {
        // 10 old readings of 1000 must be ignored: the baseline is the 30 readings of 10 before the new one
        var series = Flat(10, 1000m)
            .Concat(Enumerable.Range(11, 30).Select(i => new SeriesReading(i, Start.AddHours(i), 10m)))
            .ToList();
        series.Add(new SeriesReading(NewId, Start.AddHours(41), 12.1m));

        var found = Assert.Single(AnomalyRule.Find(series, Candidates));
        Assert.Equal(10m, found.Mean);
    }
}