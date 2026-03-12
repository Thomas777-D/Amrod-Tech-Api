using Api.Domain.Enums;

namespace Api.Domain.Entities;

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    public string CurrencyCode { get; set; } = string.Empty;

    public decimal TotalAmount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<OrderLineItem> LineItems { get; set; } = new List<OrderLineItem>();

        public void RecalculateTotal() =>
        TotalAmount = LineItems.Sum(li => li.Quantity * li.UnitPrice);
}

public class OrderLineItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public string ProductSku { get; set; } = string.Empty;

    
    public int Quantity { get; set; }

    
    public decimal UnitPrice { get; set; }
}
