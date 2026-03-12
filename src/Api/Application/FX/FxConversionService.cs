using Microsoft.Extensions.Caching.Memory;

namespace Api.Application.FX;

/// <summary>
/// FX rate provider interface.
/// </summary>
public interface IFxRatesProvider
{
    /// <summary>Returns exchange rate: 1 unit of <paramref name="fromCurrency"/> = ? ZAR</summary>
    Task<decimal> GetRateToZarAsync(string fromCurrency, CancellationToken ct = default);
}

/// <summary>
/// Mocked FX provider with static rates (approximate mid-market, March 2024).
/// In production: replace with HTTP call to SARB or commercial FX API.
/// Assumptions:
///   - CMA currencies (NAD, LSL, SZL) are pegged 1:1 to ZAR.
///   - ZWL uses approximate black-market rate (official rate is not reliable).
///   - Rates are cached for 15 minutes (configurable via FxOptions).
///   - Rounding strategy: MidpointRounding.ToEven (banker's rounding) to decimal(18,2).
/// </summary>
public class MockedFxRatesProvider(IMemoryCache cache, ILogger<MockedFxRatesProvider> logger)
    : IFxRatesProvider
{
    // Static mocked rates (1 unit of currency → ZAR)
    private static readonly Dictionary<string, decimal> _staticRates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ZAR"] = 1m,
        ["NAD"] = 1m,       // CMA peg
        ["LSL"] = 1m,       // CMA peg
        ["SZL"] = 1m,       // CMA peg
        ["BWP"] = 1.37m,    // ~1 BWP = 1.37 ZAR
        ["ZWL"] = 0.0042m,  // highly volatile; mocked
        ["MZN"] = 0.24m,
        ["ZMW"] = 0.57m,
        ["TZS"] = 0.0056m,
        ["AOA"] = 0.018m,
        ["CDF"] = 0.0054m,
        ["MGA"] = 0.0033m,
        ["MWK"] = 0.0086m,
        ["MUR"] = 0.33m,
        ["SCR"] = 1.08m,
        ["UGX"] = 0.0041m,
        ["USD"] = 18.63m,
    };

    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);
    private const string CacheKeyPrefix = "fx:rate:";

    public async Task<decimal> GetRateToZarAsync(string fromCurrency, CancellationToken ct = default)
    {
        var cacheKey = $"{CacheKeyPrefix}{fromCurrency.ToUpperInvariant()}";

        if (cache.TryGetValue(cacheKey, out decimal cached))
        {
            logger.LogDebug("FX cache HIT for {Currency}", fromCurrency);
            return cached;
        }

        logger.LogDebug("FX cache MISS for {Currency}", fromCurrency);

        
        await Task.Delay(1, ct);

        if (!_staticRates.TryGetValue(fromCurrency, out var rate))
            throw new FxRateNotFoundException($"No FX rate available for currency '{fromCurrency}'.");

        cache.Set(cacheKey, rate, CacheTtl);
        return rate;
    }
}

public class FxRateNotFoundException(string message) : Exception(message);

/// <summary>FX conversion with banker's rounding to 2 decimal places.</summary>
public interface IFxConversionService
{
    Task<decimal> ConvertToZarAsync(decimal amount, string fromCurrency, CancellationToken ct = default);
}

public class FxConversionService(IFxRatesProvider provider, ILogger<FxConversionService> logger)
    : IFxConversionService
{
    public async Task<decimal> ConvertToZarAsync(decimal amount, string fromCurrency, CancellationToken ct = default)
    {
        var rate = await provider.GetRateToZarAsync(fromCurrency, ct);
        var converted = amount * rate;

        
        var rounded = Math.Round(converted, 2, MidpointRounding.ToEven);

        logger.LogDebug("FX convert {Amount} {Currency} → {Zar} ZAR (rate={Rate})",
            amount, fromCurrency, rounded, rate);

        return rounded;
    }
}
