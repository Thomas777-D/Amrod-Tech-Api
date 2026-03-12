using Api.Data;
using Api.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Api.Application.Reports;

public record ZarReportResponse(
    decimal GrandTotalZar,
    IReadOnlyList<CurrencySummary> PerCurrencySummary
);

public record CurrencySummary(
    string CurrencyCode,
    decimal TotalOriginalAmount,
    decimal TotalInZar,
    int OrderCount,
    decimal ExchangeRateUsed
);

public interface IReportService
{
    Task<ZarReportResponse> GetOrderTotalsInZarAsync(CancellationToken ct = default);
}

public class ReportService(
    AppDbContext db,
    FX.IFxConversionService fxService,
    FX.IFxRatesProvider ratesProvider,
    ILogger<ReportService> logger) : IReportService
{
    public async Task<ZarReportResponse> GetOrderTotalsInZarAsync(CancellationToken ct = default)
    {
       
        var currencyTotals = await db.Orders
            .AsNoTracking()
            .Where(o => o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.CurrencyCode)
            .Select(g => new
            {
                CurrencyCode = g.Key,
                TotalAmount = g.Sum(o => o.TotalAmount),
                OrderCount = g.Count()
            })
            .ToListAsync(ct);

        var summaries = new List<CurrencySummary>();
        decimal grandTotal = 0m;

        foreach (var ct2 in currencyTotals)
        {
            decimal rate;
            try
            {
                rate = await ratesProvider.GetRateToZarAsync(ct2.CurrencyCode, ct);
            }
            catch (FX.FxRateNotFoundException ex)
            {
                logger.LogWarning(ex, "No FX rate for {Currency}, skipping", ct2.CurrencyCode);
                continue;
            }

            var totalZar = Math.Round(ct2.TotalAmount * rate, 2, MidpointRounding.ToEven);
            grandTotal += totalZar;

            summaries.Add(new CurrencySummary(
                ct2.CurrencyCode,
                ct2.TotalAmount,
                totalZar,
                ct2.OrderCount,
                rate));
        }

        logger.LogInformation("ZAR report computed: {CurrencyCount} currencies, grand total {Total} ZAR",
            summaries.Count, grandTotal);

        return new ZarReportResponse(grandTotal, summaries);
    }
}
