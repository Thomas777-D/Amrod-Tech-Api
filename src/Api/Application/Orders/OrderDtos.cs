using Api.Domain.Enums;

namespace Api.Application.Orders;

public record CreateOrderRequest(
    Guid CustomerId,
    string CurrencyCode,
    IReadOnlyList<CreateOrderLineItemRequest> LineItems
);

public record CreateOrderLineItemRequest(
    string ProductSku,
    int Quantity,
    decimal UnitPrice
);

public record UpdateOrderStatusRequest(
    string Status
);

public record OrderLineItemResponse(
    Guid Id,
    string ProductSku,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal
);

public record OrderResponse(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string Status,
    string CurrencyCode,
    decimal TotalAmount,
    DateTime CreatedAt,
    string RowVersionBase64,
    IReadOnlyList<OrderLineItemResponse> LineItems
);

public record OrderListResponse(
    IReadOnlyList<OrderResponse> Items,
    int TotalCount,
    int Page,
    int PageSize
);
