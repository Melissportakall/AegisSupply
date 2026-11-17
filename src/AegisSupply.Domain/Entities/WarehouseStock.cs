using AegisSupply.Domain.Exceptions;

namespace AegisSupply.Domain.Entities;

public sealed class WarehouseStock
{
    private WarehouseStock()
    {
    }

    public WarehouseStock(Guid id, Guid warehouseId, Guid productId, int quantity)
    {
        if (quantity < 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));

        Id = id;
        WarehouseId = warehouseId;
        ProductId = productId;
        Quantity = quantity;
    }

    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public long RowVersion { get; private set; }
    public Product Product { get; private set; } = null!;

    public void Decrease(int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        if (Quantity < quantity)
            throw new InsufficientStockException(ProductId);

        Quantity -= quantity;
        RowVersion++;
    }
}
