// Services/ICostCalculator.cs
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public interface ICostCalculator
{
    /// <summary>Cost of <paramref name="units"/> under the given slabs.
    /// <paramref name="priceBasis"/> is how many units one price covers (1000 for water priced per 1,000 L).</summary>
    decimal Calculate(decimal units, IEnumerable<TariffSlab> slabs, decimal priceBasis = 1m);
}