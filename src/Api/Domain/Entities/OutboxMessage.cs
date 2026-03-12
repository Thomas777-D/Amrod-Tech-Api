namespace Api.Domain.Entities;


public class OutboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string AggregateType { get; set; } = "Order";

    public Guid AggregateId { get; set; }

    public string Type { get; set; } = string.Empty;

    public string Payload { get; set; } = "{}";

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? ProcessedAtUtc { get; set; }

    public int Version { get; set; } = 1;

    public int RetryCount { get; set; } = 0;

    public bool IsDead { get; set; } = false;
}
