namespace Shared.Events;

public record OrderCreatedEvent(
    Guid OrderId,
    Guid CustomerId,
    string CurrencyCode,
    decimal TotalAmount,
    string CustomerCountryCode,
    DateTime OccurredAtUtc,
    int Version = 1
);

public record OrderStatusChangedEvent(
    Guid OrderId,
    string OldStatus,
    string NewStatus,
    DateTime OccurredAtUtc,
    int Version = 1
);
