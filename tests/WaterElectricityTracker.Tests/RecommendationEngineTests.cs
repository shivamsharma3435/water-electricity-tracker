using WaterElectricityTracker.Models;
using WaterElectricityTracker.Services;
using Xunit;

namespace WaterElectricityTracker.Tests;

public class RecommendationEngineTests
{
    private static ComparisonData Comparison(decimal? month = null, decimal? year = null) => new()
    {
        Resource = "Electricity",
        Unit = "kWh",
        IsPartialMonth = true,
        Current = new PeriodTotal("1-16 Nov 2026", 100, null),
        PreviousMonth = new PeriodTotal("1-16 Oct 2026", 100, null),
        PreviousYear = new PeriodTotal("1-16 Nov 2025", 100, null),
        MonthChangePercent = month,
        YearChangePercent = year
    };

    private static PeakHourData Parts(decimal night, decimal morning, decimal afternoon, decimal evening) => new()
    {
        HasTimeOfDayData = true,
        ReadingCount = 100,
        DayParts = new List<DayPartShare>
        {
            new("Night", "00-06", night),
            new("Morning", "06-12", morning),
            new("Afternoon", "12-18", afternoon),
            new("Evening", "18-24", evening)
        }
    };

    // No part is far from an even 25%, and night is below 20%
    private static readonly PeakHourData Balanced = Parts(18, 27, 28, 27);

    private static List<Recommendation> Run(PeakHourData peak, ComparisonData? comparison = null,
        SlabStatus? slab = null) =>
        RecommendationEngine.Generate(new RecommendationInput(
            ResourceType.Electricity, comparison ?? Comparison(), peak, slab, 30));

    [Fact]
    public void Balanced_usage_gives_no_recommendations()
    {
        Assert.Empty(Run(Balanced));
    }

    [Fact]
    public void Heavy_evening_is_flagged_as_info()
    {
        var tip = Assert.Single(Run(Parts(10, 20, 20, 50)));

        Assert.Equal(RecommendationLevel.Info, tip.Level);
        Assert.Contains("evening", tip.Message);
        Assert.Contains("100%", tip.Message);   // 50% share vs an even 25%
    }

    [Fact]
    public void High_night_share_is_a_warning()
    {
        var tip = Assert.Single(Run(Parts(22, 26, 26, 26)));

        Assert.Equal(RecommendationLevel.Warning, tip.Level);
        Assert.Contains("Night-time", tip.Message);
        Assert.Contains("22%", tip.Message);
    }

    [Fact]
    public void Night_as_the_top_part_is_reported_once_as_a_night_warning()
    {
        var tip = Assert.Single(Run(Parts(40, 20, 20, 20)));

        Assert.Equal(RecommendationLevel.Warning, tip.Level);
        Assert.Contains("Night-time", tip.Message);
    }

    [Fact]
    public void Month_increase_of_15_percent_or_more_is_a_warning()
    {
        var tip = Assert.Single(Run(Balanced, Comparison(month: 20m)));

        Assert.Equal(RecommendationLevel.Warning, tip.Level);
        Assert.Contains("20%", tip.Message);
        Assert.Contains("same days last month", tip.Message);
    }

    [Fact]
    public void Month_increase_just_below_15_percent_is_ignored()
    {
        Assert.Empty(Run(Balanced, Comparison(month: 14.9m)));
    }

    [Fact]
    public void Month_decrease_of_10_percent_or_more_is_good_news()
    {
        var tip = Assert.Single(Run(Balanced, Comparison(month: -12m)));

        Assert.Equal(RecommendationLevel.Success, tip.Level);
        Assert.Contains("12% lower", tip.Message);
    }

    [Fact]
    public void Year_increase_of_20_percent_or_more_is_info()
    {
        var tip = Assert.Single(Run(Balanced, Comparison(year: 25m)));

        Assert.Equal(RecommendationLevel.Info, tip.Level);
        Assert.Contains("25% higher", tip.Message);
    }

    [Fact]
    public void Close_to_a_more_expensive_slab_is_a_warning()
    {
        // 90 used, next slab starts at 100: 10 left, which is 10% of 100 (limit is 15%)
        var slab = new SlabStatus(90m, 10m, 5m, 7m, "per kWh");

        var tip = Assert.Single(Run(Balanced, slab: slab));

        Assert.Equal(RecommendationLevel.Warning, tip.Level);
        Assert.Contains("10 kWh away", tip.Message);
    }

    [Fact]
    public void Far_from_the_next_slab_gives_no_tip()
    {
        var slab = new SlabStatus(50m, 50m, 5m, 7m, "per kWh");

        Assert.Empty(Run(Balanced, slab: slab));
    }

    [Fact]
    public void A_cheaper_next_slab_gives_no_tip()
    {
        var slab = new SlabStatus(90m, 10m, 7m, 5m, "per kWh");

        Assert.Empty(Run(Balanced, slab: slab));
    }

    [Fact]
    public void Warnings_come_before_good_news()
    {
        var slab = new SlabStatus(90m, 10m, 5m, 7m, "per kWh");

        var result = Run(Balanced, Comparison(month: -12m), slab);

        Assert.Equal(2, result.Count);
        Assert.Equal(RecommendationLevel.Warning, result[0].Level);
        Assert.Equal(RecommendationLevel.Success, result[1].Level);
    }

    [Fact]
    public void No_readings_gives_a_data_tip()
    {
        var tip = Assert.Single(Run(new PeakHourData { ReadingCount = 0 }));

        Assert.Equal(RecommendationLevel.Info, tip.Level);
        Assert.Contains("no electricity readings", tip.Message);
    }

    [Fact]
    public void Date_only_readings_give_a_data_tip()
    {
        var tip = Assert.Single(Run(new PeakHourData { ReadingCount = 10, HasTimeOfDayData = false }));

        Assert.Equal(RecommendationLevel.Info, tip.Level);
        Assert.Contains("no time of day", tip.Message);
    }
}