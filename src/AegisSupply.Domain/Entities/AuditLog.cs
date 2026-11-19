namespace AegisSupply.Domain.Entities;

public sealed class AuditLog
{
    private AuditLog()
    {
    }

    public AuditLog(
        Guid id,
        string entityName,
        string entityId,
        string action,
        string changes,
        DateTimeOffset occurredAt)
    {
        Id = id;
        EntityName = entityName;
        EntityId = entityId;
        Action = action;
        Changes = changes;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }
    public string EntityName { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string Changes { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
}
