using Api.Application.Exceptions;
using Api.Application.Orders;
using Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(Policy = AuthPolicies.ReadPolicy)]
[Produces("application/json")]
public class OrdersController(IOrderService orderService) : ControllerBase
{
    /// <summary>Create an order — validates country/currency, publishes OrderCreated via Outbox.</summary>
    [HttpPost]
    [Authorize(Policy = AuthPolicies.WritePolicy)]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
    {
        try
        {
            var order = await orderService.CreateAsync(request, ct);
            Response.Headers.ETag = $"\"{order.RowVersionBase64}\"";
            return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
        }
        catch (ValidationException ex) { return Problem(ex.Message, statusCode: 400, title: "Validation Error"); }
        catch (NotFoundException    ex) { return Problem(ex.Message, statusCode: 404, title: "Not Found"); }
    }

    /// <summary>Get an order by ID including line items. Supports ETag / If-None-Match caching.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var order = await orderService.GetByIdAsync(id, ct);
        if (order is null) return NotFound();

        var etag = $"\"{order.RowVersionBase64}\"";

        if (Request.Headers.TryGetValue("If-None-Match", out var ifNoneMatch) && ifNoneMatch == etag)
            return StatusCode(304);

        Response.Headers.ETag = etag;
        return Ok(order);
    }

    /// <summary>List orders — filter by customer/status, sort, paginate.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(OrderListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid?   customerId,
        [FromQuery] string? status,
        [FromQuery] int     page     = 1,
        [FromQuery] int     pageSize = 20,
        [FromQuery] string? sort     = null,
        CancellationToken   ct       = default)
    {
        var result = await orderService.ListAsync(customerId, status, page, pageSize, sort, ct);
        return Ok(result);
    }

    /// <summary>
    /// Update order status. Requires Idempotency-Key header.
   /// </summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Policy = AuthPolicies.WritePolicy)]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        [FromBody]  UpdateOrderStatusRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromHeader(Name = "If-Match")]        string? ifMatch,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return Problem("Idempotency-Key header is required.", statusCode: 428, title: "Precondition Required");

        byte[] rowVersion;
        try
        {
            var raw = (ifMatch ?? string.Empty).Trim('"');
            rowVersion = string.IsNullOrEmpty(raw) ? Array.Empty<byte>() : Convert.FromBase64String(raw);
        }
        catch
        {
            return Problem("Invalid If-Match header — expected a base64 ETag value.", statusCode: 400);
        }

        try
        {
            var updated = await orderService.UpdateStatusAsync(id, request, idempotencyKey, rowVersion, ct);
            Response.Headers.ETag = $"\"{updated.RowVersionBase64}\"";
            return Ok(updated);
        }
        catch (ValidationException ex) { return Problem(ex.Message, statusCode: 400, title: "Validation Error"); }
        catch (NotFoundException    ex) { return Problem(ex.Message, statusCode: 404, title: "Not Found"); }
        catch (ConflictException    ex) { return Problem(ex.Message, statusCode: 409, title: "Concurrency Conflict"); }
    }
}
