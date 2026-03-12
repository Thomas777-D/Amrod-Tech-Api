namespace Shared.Constants;

/// <summary>
/// SADC country → accepted ISO 4217 currency codes.
/// Common Monetary Area (CMA): ZA, NA, LS, SZ all peg to ZAR.
/// </summary>
public static class SadcCountryCurrency
{
    /// <summary>Primary currency per country (used for FX reporting default).</summary>
    public static readonly IReadOnlyDictionary<string, string> PrimaryMapping =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ZA"] = "ZAR",
            ["NA"] = "NAD",  // Namibia — CMA, pegged 1:1 to ZAR
            ["LS"] = "LSL",  // Lesotho — CMA, pegged 1:1 to ZAR
            ["SZ"] = "SZL",  // Eswatini — CMA, pegged 1:1 to ZAR
            ["BW"] = "BWP",
            ["ZW"] = "ZWL",
            ["MZ"] = "MZN",
            ["ZM"] = "ZMW",
            ["TZ"] = "TZS",
            ["AO"] = "AOA",
            ["CD"] = "CDF",
            ["MG"] = "MGA",
            ["MW"] = "MWK",
            ["MU"] = "MUR",
            ["SC"] = "SCR",
            ["UG"] = "UGX",
        };

    /// <summary>
    /// Full set of accepted currencies per country.
    /// Zimbabwe officially accepts multiple currencies; CMA members also accept ZAR.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> AcceptedCurrencies =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["ZA"] = new HashSet<string> { "ZAR" },
            ["NA"] = new HashSet<string> { "NAD", "ZAR" },
            ["LS"] = new HashSet<string> { "LSL", "ZAR" },
            ["SZ"] = new HashSet<string> { "SZL", "ZAR" },
            ["BW"] = new HashSet<string> { "BWP" },
            ["ZW"] = new HashSet<string> { "ZWL", "USD", "ZAR" },
            ["MZ"] = new HashSet<string> { "MZN", "USD" },
            ["ZM"] = new HashSet<string> { "ZMW" },
            ["TZ"] = new HashSet<string> { "TZS" },
            ["AO"] = new HashSet<string> { "AOA" },
            ["CD"] = new HashSet<string> { "CDF", "USD" },
            ["MG"] = new HashSet<string> { "MGA" },
            ["MW"] = new HashSet<string> { "MWK" },
            ["MU"] = new HashSet<string> { "MUR" },
            ["SC"] = new HashSet<string> { "SCR" },
            ["UG"] = new HashSet<string> { "UGX" },
        };

    public static bool IsValidPairing(string countryCode, string currencyCode)
    {
        if (AcceptedCurrencies.TryGetValue(countryCode, out var accepted))
            return accepted.Contains(currencyCode, StringComparer.OrdinalIgnoreCase);
        return false;
    }
}
