using System.Globalization;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public enum RecommendationLevel { Warning, Info, Success }

public record Recommendation(RecommendationLevel Level, string Message, string? Tip = null);

public record RecommendationInput(
    ResourceType Resource,
    ComparisonData Comparison,
    PeakHourData PeakHours,
    SlabStatus? Slab,
    int WindowDays);

public static class RecommendationEngine
{
    // Rules of thumb, not science: tune them here
    private const decimal DayPartFairShare = 25m;      // 6 of 24 hours
    private const decimal DayPartAbovePercent = 25m;   // flag a day part this far above an even spread
    private const decimal NightSharePercent = 20m;
    private const decimal MonthUpPercent = 15m;
    private const decimal MonthDownPercent = 10m;
    private const decimal YearUpPercent = 20m;
    private const decimal YearDownPercent = 10m;
    private const decimal NearSlabFraction = 0.15m;

    public static List<Recommendation> Generate(RecommendationInput input)
    {
        var list = new List<Recommendation>();
        var name = input.Resource.ToString().ToLowerInvariant();

        AddTimeOfDay(list, input, name);
        AddComparison(list, input, name);
        AddSlab(list, input);

        // Warnings first, then info, then good news (OrderBy is stable)
        return list.OrderBy(r => r.Level).ToList();
    }

    private static void AddTimeOfDay(List<Recommendation> list, RecommendationInput input, string name)
    {
        var peak = input.PeakHours;

        if (peak.ReadingCount == 0)
        {
            list.Add(new Recommendation(RecommendationLevel.Info,
                $"There are no {name} readings in the last {input.WindowDays} days.",
                "Add recent readings to keep these insights accurate."));
            return;
        }

        if (!peak.HasTimeOfDayData)
        {
            list.Add(new Recommendation(RecommendationLevel.Info,
                "Your recent readings have no time of day, so peak-hour tips aren't available.",
                "Add readings with times, ideally hourly, to unlock them."));
            return;
        }

        if (peak.DayParts.Count == 0) return;

        var night = peak.DayParts.FirstOrDefault(p => p.Name == "Night");
        if (night is not null && night.Percent >= NightSharePercent)
        {
            var tip = input.Resource == ResourceType.Water
                ? "A steady night-time flow can mean a leak. Check your meter before bed and again after waking, with every tap off."
                : "Look for devices left on overnight: old fridges, chargers, set-top boxes, water heaters on timers.";

            list.Add(new Recommendation(RecommendationLevel.Warning,
                $"Night-time ({Range(night.Hours)}) accounts for {Whole(night.Percent)}% of your daily {name} use.",
                tip));
        }

        var top = peak.DayParts.MaxBy(p => p.Percent)!;
        var above = (top.Percent / DayPartFairShare - 1m) * 100m;

        // A high night share is already covered above
        if (top.Name != "Night" && above >= DayPartAbovePercent)
        {
            var part = top.Name.ToLowerInvariant();
            var tip = input.Resource == ResourceType.Water
                ? $"Spread laundry, dishwashing and garden watering through the day instead of the {part}."
                : $"Move heavy appliances such as the washing machine, iron or water heater out of the {part}.";

            list.Add(new Recommendation(RecommendationLevel.Info,
                $"Your {part} {name} use ({Range(top.Hours)}) is about {Whole(above)}% above an even spread across the day.",
                tip));
        }
    }

    private static void AddComparison(List<Recommendation> list, RecommendationInput input, string name)
    {
        var c = input.Comparison;
        var monthRef = c.IsPartialMonth ? "the same days last month" : "last month";
        var yearRef = c.IsPartialMonth ? "the same days last year" : "the same month last year";

        if (c.MonthChangePercent is decimal month)
        {
            if (month >= MonthUpPercent)
            {
                list.Add(new Recommendation(RecommendationLevel.Warning,
                    $"Your {name} use is {Whole(month)}% higher than {monthRef}.",
                    "Check the readings list for a day that stands out, and compare your peak hours with last month."));
            }
            else if (month <= -MonthDownPercent)
            {
                list.Add(new Recommendation(RecommendationLevel.Success,
                    $"Your {name} use is {Whole(-month)}% lower than {monthRef}. Nice work."));
            }
        }

        if (c.YearChangePercent is decimal year)
        {
            if (year >= YearUpPercent)
            {
                list.Add(new Recommendation(RecommendationLevel.Info,
                    $"Your {name} use is {Whole(year)}% higher than {yearRef}."));
            }
            else if (year <= -YearDownPercent)
            {
                list.Add(new Recommendation(RecommendationLevel.Success,
                    $"Your {name} use is {Whole(-year)}% lower than {yearRef}. Nice work."));
            }
        }
    }

    private static void AddSlab(List<Recommendation> list, RecommendationInput input)
    {
        var slab = input.Slab;
        if (slab is null || slab.NextPrice <= slab.CurrentPrice) return;

        var nextFrom = slab.UnitsUsed + slab.UnitsToNextSlab;
        if (slab.UnitsToNextSlab / nextFrom > NearSlabFraction) return;

        var unit = UnitConverter.StandardUnitLabel(input.Resource);
        var left = slab.UnitsToNextSlab.ToString("#,##0.##", CultureInfo.InvariantCulture);

        list.Add(new Recommendation(RecommendationLevel.Warning,
            $"You're {left} {unit} away from the next price slab this month. Beyond it you'd pay " +
            $"{Pricing.Price(slab.NextPrice)} {slab.BasisLabel} instead of {Pricing.Price(slab.CurrentPrice)}.",
            "Cutting back a little for the rest of the month keeps those units at the lower price."));
    }

    // "18-24" -> "18:00-24:00"
    private static string Range(string hours) =>
        string.Join("-", hours.Split('-').Select(h => h + ":00"));

    private static string Whole(decimal value) =>
        Math.Round(value, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
}