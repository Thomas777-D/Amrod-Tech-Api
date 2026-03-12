namespace Api.Domain.Entities;

/// <summary>
/// Stores processed idempotency keys to enable safe retries on status updates.
/// Keyed by (IdempotencyKey, OperationType).
/// </summary>
public class IdempotencyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string IdempotencyKey { get; set; } = string.Empty;
    public string OperationType { get; set; } = string.Empty;
    public string ResponsePayload { get; set; } = "{}";
    public int HttpStatusCode { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
