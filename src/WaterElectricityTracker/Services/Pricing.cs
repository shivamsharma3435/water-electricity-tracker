// Services/Pricing.cs
using System.Globalization;
using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public static class Pricing
{
    public const string CurrencySymbol = "₹";

    // Water slabs are priced per 1,000 L; electricity per 1 kWh
    public static decimal Basis(ResourceType resource) =>
        resource == ResourceType.Water ? 1000m : 1m;

    public static string BasisLabel(ResourceType resource) =>
        resource == ResourceType.Water ? "per 1,000 L" : "per kWh";

    public static string Money(decimal amount) =>
        CurrencySymbol + amount.ToString("N2", CultureInfo.InvariantCulture);

    public static string Price(decimal price) =>
        CurrencySymbol + price.ToString("0.00##", CultureInfo.InvariantCulture);
}