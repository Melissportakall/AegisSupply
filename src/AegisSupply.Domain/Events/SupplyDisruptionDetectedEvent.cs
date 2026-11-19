namespace AegisSupply.Domain.Events;

public sealed record SupplyDisruptionDetectedEvent(
    Guid EventId,
    Guid WarehouseId,
    Guid ProductId,
    int RemainingQuantity,
    DateTimeOffset OccurredAt) : IDomainEvent;
