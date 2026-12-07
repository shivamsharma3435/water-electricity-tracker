// Services/CostCalculator.cs
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public class CostCalculator : ICostCalculator
{
    public decimal Calculate(decimal units, IEnumerable<TariffSlab> slabs, decimal priceBasis = 1m)
    {
        if (priceBasis <= 0) throw new ArgumentOutOfRangeException(nameof(priceBasis));
        if (units <= 0) return 0;

        decimal total = 0;
        foreach (var slab in slabs.OrderBy(s => s.FromUnit))
        {
            if (units <= slab.FromUnit) break;
            var upper = slab.ToUnit ?? units;
            var unitsInSlab = Math.Min(units, upper) - slab.FromUnit;
            total += unitsInSlab * slab.PricePerUnit / priceBasis;
        }

        return Math.Round(total, 2, MidpointRounding.AwayFromZero);
    }
}