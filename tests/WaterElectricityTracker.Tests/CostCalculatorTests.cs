using WaterElectricityTracker.Models;
using WaterElectricityTracker.Services;
using Xunit;

namespace WaterElectricityTracker.Tests;

public class CostCalculatorTests
{
    private readonly CostCalculator _calc = new();

    // 0-100 at 5, 100-300 at 7, 300+ at 9
    private static List<TariffSlab> ThreeSlabs() => new()
    {
        new() { FromUnit = 0,   ToUnit = 100,  PricePerUnit = 5 },
        new() { FromUnit = 100, ToUnit = 300,  PricePerUnit = 7 },
        new() { FromUnit = 300, ToUnit = null, PricePerUnit = 9 },
    };

    [Fact]
    public void Usage_spanning_all_slabs_is_priced_per_band()
    {
        // 100*5 + 200*7 + 50*9
        Assert.Equal(2350m, _calc.Calculate(350, ThreeSlabs()));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(50, 250)]
    [InlineData(100, 500)]     // exactly on a boundary
    [InlineData(101, 507)]
    [InlineData(300, 1900)]    // 500 + 200*7
    [InlineData(301, 1909)]
    public void Boundaries_are_priced_correctly(decimal units, decimal expected)
    {
        Assert.Equal(expected, _calc.Calculate(units, ThreeSlabs()));
    }

    [Fact]
    public void Slab_order_does_not_matter()
    {
        var shuffled = ThreeSlabs();
        shuffled.Reverse();
        Assert.Equal(2350m, _calc.Calculate(350, shuffled));
    }

    [Fact]
    public void Flat_rate_is_a_single_open_slab()
    {
        var flat = new List<TariffSlab> { new() { FromUnit = 0, ToUnit = null, PricePerUnit = 6.5m } };
        Assert.Equal(65m, _calc.Calculate(10, flat));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Zero_or_negative_usage_costs_nothing(decimal units)
    {
        Assert.Equal(0m, _calc.Calculate(units, ThreeSlabs()));
    }

    [Fact]
    public void No_slabs_costs_nothing()
    {
        Assert.Equal(0m, _calc.Calculate(100, new List<TariffSlab>()));
    }

    [Fact]
    public void Water_is_priced_per_1000_litres()
    {
        // 0-15,000 L at 10 per 1,000 L, then 20 per 1,000 L: 15*10 + 5*20
        var water = new List<TariffSlab>
        {
            new() { FromUnit = 0,      ToUnit = 15000, PricePerUnit = 10 },
            new() { FromUnit = 15000,  ToUnit = null,  PricePerUnit = 20 },
        };
        Assert.Equal(250m, _calc.Calculate(20000, water, priceBasis: 1000m));
    }

    [Fact]
    public void Result_is_rounded_to_two_decimals()
    {
        var odd = new List<TariffSlab> { new() { FromUnit = 0, ToUnit = null, PricePerUnit = 0.3333m } };
        Assert.Equal(1.00m, _calc.Calculate(3, odd));   // 0.9999 -> 1.00
    }

    [Fact]
    public void Non_positive_price_basis_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _calc.Calculate(10, ThreeSlabs(), priceBasis: 0));
    }
}