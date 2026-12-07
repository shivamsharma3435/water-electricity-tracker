using WaterElectricityTracker.Models;

namespace WaterElectricityTracker.Services;

public static class UnitConverter
{
    // Water is stored and shown in litres, electricity in kWh
    public static string StandardUnitLabel(ResourceType resource) =>
        resource == ResourceType.Water ? "L" : "kWh";

    /// <summary>A blank unit means the standard unit. Returns false for any other unit.</summary>
    public static bool TryToStandard(ResourceType resource, string? unit, decimal value, out decimal result)
    {
        var u = (unit ?? "").Trim().ToLowerInvariant();

        var ok = resource == ResourceType.Water
            ? u is "" or "l" or "litre" or "litres" or "liter" or "liters"
            : u is "" or "kwh";

        result = ok ? value : 0;
        return ok;
    }
}