namespace Api.Domain.Enums;

public enum OrderStatus
{
    Pending = 0,
    Paid = 1,
    Fulfilled = 2,
    Cancelled = 3
}

public static class OrderStatusTransitions
{
    private static readonly Dictionary<OrderStatus, HashSet<OrderStatus>> _allowed = new()
    {
        [OrderStatus.Pending]   = new() { OrderStatus.Paid, OrderStatus.Cancelled },
        [OrderStatus.Paid]      = new() { OrderStatus.Fulfilled, OrderStatus.Cancelled },
        [OrderStatus.Fulfilled] = new(),   
        [OrderStatus.Cancelled] = new(),   
    };

    public static bool IsAllowed(OrderStatus from, OrderStatus to) =>
        _allowed.TryGetValue(from, out var allowed) && allowed.Contains(to);
}
