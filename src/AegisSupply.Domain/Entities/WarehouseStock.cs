using AegisSupply.Domain.Exceptions;
using AegisSupply.Domain.Events;

namespace AegisSupply.Domain.Entities;

public sealed class WarehouseStock : IHasDomainEvents
{
    private readonly List<IDomainEvent> _domainEvents = [];

    private WarehouseStock()
    {
    }

    public WarehouseStock(
        Guid id,
        Guid warehouseId,
        Guid productId,
        int quantity,
        Product product)
    {
        if (quantity < 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        if (product.Id != productId)
            throw new ArgumentException("The product identifier must match the stock product.", nameof(product));

        Id = id;
        WarehouseId = warehouseId;
        ProductId = productId;
        Quantity = quantity;
        Product = product;
    }

    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public long RowVersion { get; private set; }
    public Product Product { get; private set; } = null!;
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents;

    public void Decrease(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        if (Quantity < quantity)
            throw new InsufficientStockException(ProductId);

        var previousQuantity = Quantity;
        Quantity -= quantity;
        RowVersion++;

        if (Product is null)
            throw new InvalidOperationException("Product must be loaded before changing warehouse stock.");

        if (previousQuantity >= Product.CriticalStockLevel &&
            Quantity < Product.CriticalStockLevel)
        {
            _domainEvents.Add(new SupplyDisruptionDetectedEvent(
                Guid.NewGuid(),
                WarehouseId,
                ProductId,
                Quantity,
                DateTimeOffset.UtcNow));
        }
    }

    public void ClearDomainEvents() => _domainEvents.Clear();
}
