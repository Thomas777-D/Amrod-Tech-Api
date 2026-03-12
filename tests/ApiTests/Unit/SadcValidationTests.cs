using FluentAssertions;
using Shared.Constants;
using Xunit;

namespace Api.Tests.Unit;

public class SadcCountryCurrencyTests
{
    [Theory]
    [InlineData("ZA", "ZAR", true)]
    [InlineData("NA", "NAD", true)]
    [InlineData("NA", "ZAR", true)]   // CMA — NAD + ZAR both accepted
    [InlineData("LS", "LSL", true)]
    [InlineData("LS", "ZAR", true)]   // CMA
    [InlineData("SZ", "SZL", true)]
    [InlineData("ZW", "ZWL", true)]
    [InlineData("ZW", "USD", true)]   // Zimbabwe multi-currency
    [InlineData("ZW", "ZAR", true)]
    [InlineData("BW", "BWP", true)]
    [InlineData("ZA", "USD", false)]  // USD not accepted in ZA
    [InlineData("BW", "ZAR", false)]  // ZAR not accepted in BW
    [InlineData("XX", "ZAR", false)]  // Non-SADC country
    public void IsValidPairing_ShouldReturn_ExpectedResult(string country, string currency, bool expected)
    {
        var result = SadcCountryCurrency.IsValidPairing(country, currency);
        result.Should().Be(expected);
    }

    [Fact]
    public void AllSadcCountries_HavePrimaryMapping()
    {
        foreach (var country in SadcCountryCurrency.AcceptedCurrencies.Keys)
        {
            SadcCountryCurrency.PrimaryMapping.Should().ContainKey(country,
                because: $"country {country} should have a primary currency mapping");
        }
    }
}
