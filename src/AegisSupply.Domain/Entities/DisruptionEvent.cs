namespace AegisSupply.Domain.Entities;

public enum DisruptionStatus
{
    Detected,
    ProposalsReady,
    Resolved
}

public sealed class DisruptionEvent
{
    private DisruptionEvent()
    {
    }

    public DisruptionEvent(Guid id, Guid warehouseId, Guid productId, string disruptionType)
    {
        if (string.IsNullOrWhiteSpace(disruptionType))
            throw new ArgumentException("Disruption type is required.", nameof(disruptionType));

        Id = id;
        WarehouseId = warehouseId;
        ProductId = productId;
        DisruptionType = disruptionType;
        Status = DisruptionStatus.Detected;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ProductId { get; private set; }
    public string DisruptionType { get; private set; } = string.Empty;
    public DisruptionStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
