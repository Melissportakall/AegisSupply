namespace AegisSupply.Domain.Entities;

public sealed class Order
{
    private Order()
    {
    }

    public Order(Guid id, Guid warehouseId, DateTimeOffset createdAt, IReadOnlyCollection<OrderLine> lines)
    {
        if (lines.Count == 0)
            throw new ArgumentException("An order must contain at least one line.", nameof(lines));

        Id = id;
        WarehouseId = warehouseId;
        CreatedAt = createdAt;
        Lines = lines.ToList();
    }

    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public ICollection<OrderLine> Lines { get; private set; } = new List<OrderLine>();
}
