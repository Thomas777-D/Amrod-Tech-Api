using System.Text.Json;
using Api.Application.Exceptions;
using Api.Data;
using Api.Domain.Entities;
using Api.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Shared.Constants;
using Shared.Events;

namespace Api.Application.Orders;

public interface IOrderService
{
    Task<OrderResponse> CreateAsync(CreateOrderRequest request, CancellationToken ct = default);
    Task<OrderResponse?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<OrderListResponse> ListAsync(Guid? customerId, string? status, int page, int pageSize, string? sort, CancellationToken ct = default);
    Task<OrderResponse> UpdateStatusAsync(Guid orderId, UpdateOrderStatusRequest request, string idempotencyKey, byte[] rowVersion, CancellationToken ct = default);
}

public class OrderService(
    AppDbContext            db,
    ILogger<OrderService>   logger) : IOrderService
{
    public async Task<OrderResponse> CreateAsync(CreateOrderRequest request, CancellationToken ct = default)
    {
        var customer = await db.Customers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, ct)
            ?? throw new NotFoundException($"Customer {request.CustomerId} not found.");

        if (!SadcCountryCurrency.IsValidPairing(customer.CountryCode, request.CurrencyCode))
            throw new ValidationException(
                $"Currency '{request.CurrencyCode}' is not valid for country '{customer.CountryCode}'.");

        if (!request.LineItems.Any())
            throw new ValidationException("Order must contain at least one line item.");

        foreach (var li in request.LineItems)
        {
            if (li.Quantity <= 0)  throw new ValidationException($"Quantity must be > 0 for SKU '{li.ProductSku}'.");
            if (li.UnitPrice < 0)  throw new ValidationException($"UnitPrice must be >= 0 for SKU '{li.ProductSku}'.");
        }

        var order = new Order
        {
            CustomerId   = customer.Id,
            CurrencyCode = request.CurrencyCode.ToUpperInvariant(),
            LineItems    = request.LineItems.Select(li => new OrderLineItem
            {
                ProductSku = li.ProductSku,
                Quantity   = li.Quantity,
                UnitPrice  = li.UnitPrice
            }).ToList()
        };
        order.RecalculateTotal();

        // Outbox written atomically in same transaction as the Order
        var outbox = new OutboxMessage
        {
            AggregateType = "Order",
            AggregateId   = order.Id,
            Type          = "OrderCreated",
            Payload       = JsonSerializer.Serialize(new OrderCreatedEvent(
                order.Id, order.CustomerId, order.CurrencyCode,
                order.TotalAmount, customer.CountryCode, DateTime.UtcNow)),
            OccurredAtUtc = DateTime.UtcNow
        };

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                db.Orders.Add(order);
                db.OutboxMessages.Add(outbox);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        });

        logger.LogInformation(
            "Order {OrderId} created for customer {CustomerId} ({Currency}), total={Total}",
            order.Id, order.CustomerId, order.CurrencyCode, order.TotalAmount);

        return await GetByIdAsync(order.Id, ct)
               ?? throw new InvalidOperationException("Order not found after creation.");
    }

    public async Task<OrderResponse?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.LineItems)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        return order is null ? null : MapToResponse(order);
    }

    public async Task<OrderListResponse> ListAsync(
        Guid? customerId, string? status, int page, int pageSize,
        string? sort, CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        page     = Math.Max(1, page);

        var query = db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.LineItems)
            .AsQueryable();

        if (customerId.HasValue)
            query = query.Where(o => o.CustomerId == customerId.Value);

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var parsedStatus))
            query = query.Where(o => o.Status == parsedStatus);

        query = sort?.ToLower() switch
        {
            "totalamount_asc"  => query.OrderBy(o => o.TotalAmount),
            "totalamount_desc" => query.OrderByDescending(o => o.TotalAmount),
            _                  => query.OrderByDescending(o => o.CreatedAt)
        };

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new OrderListResponse(items.Select(MapToResponse).ToList(), total, page, pageSize);
    }

    public async Task<OrderResponse> UpdateStatusAsync(
        Guid orderId, UpdateOrderStatusRequest request,
        string idempotencyKey, byte[] rowVersion, CancellationToken ct = default)
    {
        const string opType = "UpdateOrderStatus";

        // Return stored result for duplicate requests (idempotent replay)
        var existing = await db.IdempotencyRecords.AsNoTracking()
            .FirstOrDefaultAsync(r =>
                r.IdempotencyKey == idempotencyKey && r.OperationType == opType, ct);

        if (existing is not null)
        {
            logger.LogInformation("Idempotent replay for key {Key}", idempotencyKey);
            return JsonSerializer.Deserialize<OrderResponse>(existing.ResponsePayload)!;
        }

        if (!Enum.TryParse<OrderStatus>(request.Status, ignoreCase: true, out var newStatus))
            throw new ValidationException($"Invalid status value: '{request.Status}'.");

        var order = await db.Orders
            .Include(o => o.Customer)
            .Include(o => o.LineItems)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw new NotFoundException($"Order {orderId} not found.");

        if (!OrderStatusTransitions.IsAllowed(order.Status, newStatus))
            throw new ValidationException(
                $"Transition from '{order.Status}' to '{newStatus}' is not permitted.");

        order.Status     = newStatus;
        order.RowVersion = rowVersion; // triggers concurrency check

        var record = new IdempotencyRecord
        {
            IdempotencyKey   = idempotencyKey,
            OperationType    = opType,
            HttpStatusCode   = 200,
            ResponsePayload  = "{}" // placeholder; updated after save
        };

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                db.IdempotencyRecords.Add(record);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync(ct);
                throw new ConflictException(
                    "Order was modified by another request. Refresh and retry with the latest ETag.");
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        });

        // Store serialised response for future replays
        var response = MapToResponse(order);
        record.ResponsePayload = JsonSerializer.Serialize(response);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Order {OrderId} status → {Status}", orderId, newStatus);
        return response;
    }

    private static OrderResponse MapToResponse(Order o) => new(
        o.Id,
        o.CustomerId,
        o.Customer?.Name ?? string.Empty,
        o.Status.ToString(),
        o.CurrencyCode,
        o.TotalAmount,
        o.CreatedAt,
        Convert.ToBase64String(o.RowVersion),
        o.LineItems.Select(li => new OrderLineItemResponse(
            li.Id, li.ProductSku, li.Quantity, li.UnitPrice, li.Quantity * li.UnitPrice
        )).ToList()
    );
}
