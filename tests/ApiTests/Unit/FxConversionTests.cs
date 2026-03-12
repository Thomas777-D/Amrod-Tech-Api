using Api.Application.FX;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Api.Tests.Unit;

public class FxConversionTests
{
    private readonly IFxRatesProvider _provider;
    private readonly FxConversionService _service;

    public FxConversionTests()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        _provider = new MockedFxRatesProvider(cache, NullLogger<MockedFxRatesProvider>.Instance);
        _service = new FxConversionService(_provider, NullLogger<FxConversionService>.Instance);
    }

    [Fact]
    public async Task ConvertZarToZar_Returns_SameAmount()
    {
        var result = await _service.ConvertToZarAsync(100m, "ZAR");
        result.Should().Be(100m);
    }

    [Fact]
    public async Task ConvertNadToZar_Returns_PeggedAmount()
    {
        // CMA peg: 1:1
        var result = await _service.ConvertToZarAsync(100m, "NAD");
        result.Should().Be(100m);
    }

    [Fact]
    public async Task ConvertUsdToZar_AppliesRate()
    {
        // USD rate is ~18.63; 10 USD × 18.63 = 186.30
        var result = await _service.ConvertToZarAsync(10m, "USD");
        result.Should().Be(186.30m);
    }

    [Theory]
    [InlineData(1.005, 1.00)]   // banker's rounding: .5 rounds to even (0) → 1.00
    [InlineData(1.015, 1.02)]   // .5 rounds to even (2) → 1.02
    [InlineData(1.025, 1.02)]   // .5 rounds to even (2) → 1.02
    [InlineData(1.035, 1.04)]   // .5 rounds to even (4) → 1.04
    public void BankersRounding_IsApplied(double input, double expected)
    {
        var rounded = Math.Round((decimal)input, 2, MidpointRounding.ToEven);
        rounded.Should().Be((decimal)expected);
    }

    [Fact]
    public async Task UnknownCurrency_Throws_FxRateNotFoundException()
    {
        var act = async () => await _service.ConvertToZarAsync(100m, "XYZ");
        await act.Should().ThrowAsync<FxRateNotFoundException>();
    }
}
