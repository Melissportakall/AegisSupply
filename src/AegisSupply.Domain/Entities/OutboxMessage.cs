namespace AegisSupply.Domain.Entities;

public sealed class OutboxMessage
{
    private OutboxMessage()
    {
    }

    public OutboxMessage(Guid id, string type, string payload, DateTimeOffset occurredAt)
    {
        if (string.IsNullOrWhiteSpace(type))
            throw new ArgumentException("Message type is required.", nameof(type));
        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Message payload is required.", nameof(payload));

        Id = id;
        Type = type;
        Payload = payload;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }
    public string Type { get; private set; } = string.Empty;
    public string Payload { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }

    public void Claim(DateTimeOffset lockedUntil)
    {
        LockedUntil = lockedUntil;
        Attempts++;
    }

    public void MarkProcessed(DateTimeOffset processedAt)
    {
        ProcessedAt = processedAt;
        LockedUntil = null;
        LastError = null;
    }

    public void RecordFailure(string error, DateTimeOffset retryAfter)
    {
        LastError = error.Length <= 4000 ? error : error[..4000];
        LockedUntil = retryAfter;
    }
}
