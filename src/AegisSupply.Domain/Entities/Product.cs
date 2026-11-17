namespace AegisSupply.Domain.Entities;

public sealed class Product
{
    private Product()
    {
    }

    public Product(Guid id, string sku, string name, decimal unitPrice, int criticalStockLevel)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new ArgumentException("Product SKU is required.", nameof(sku));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Product name is required.", nameof(name));
        if (unitPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(unitPrice));
        if (criticalStockLevel < 0)
            throw new ArgumentOutOfRangeException(nameof(criticalStockLevel));

        Id = id;
        SKU = sku;
        Name = name;
        UnitPrice = unitPrice;
        CriticalStockLevel = criticalStockLevel;
    }

    public Guid Id { get; private set; }
    public string SKU { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public int CriticalStockLevel { get; private set; }
}
