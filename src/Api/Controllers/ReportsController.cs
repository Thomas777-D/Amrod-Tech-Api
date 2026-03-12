using Api.Application.Reports;
using Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = AuthPolicies.ReadPolicy)]
[Produces("application/json")]
public class ReportsController(IReportService reportService) : ControllerBase
{
    /// <summary>
    /// Returns all non-cancelled order totals converted to ZAR plus per-currency breakdown.
    /// Rates are cached for 15 minutes. Rounding: MidpointRounding.ToEven (banker's rounding).
    /// </summary>
    [HttpGet("orders/zar")]
    [ProducesResponseType(typeof(ZarReportResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrderTotalsInZar(CancellationToken ct)
    {
        try
        {
            var report = await reportService.GetOrderTotalsInZarAsync(ct);
            return Ok(report);
        }
        catch (Exception ex)
        {
            return Problem(ex.Message, statusCode: 500, title: "Report Error");
        }
    }
}
