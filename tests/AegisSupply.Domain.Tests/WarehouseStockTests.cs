using AegisSupply.Domain.Entities;
using AegisSupply.Domain.Events;
using AegisSupply.Domain.Exceptions;

namespace AegisSupply.Domain.Tests;

public sealed class WarehouseStockTests
{
    [Fact]
    public void Decrease_emits_event_only_when_stock_crosses_critical_level()
    {
        var product = CreateProduct(criticalStockLevel: 20);
        var stock = CreateStock(product, quantity: 25);

        stock.Decrease(6);
        stock.Decrease(1);

        var disruption = Assert.IsType<SupplyDisruptionDetectedEvent>(Assert.Single(stock.DomainEvents));
        Assert.Equal(19, disruption.RemainingQuantity);
        Assert.Equal(stock.WarehouseId, disruption.WarehouseId);
        Assert.Equal(product.Id, disruption.ProductId);
    }

    [Fact]
    public void Decrease_does_not_emit_event_while_stock_stays_above_critical_level()
    {
        var product = CreateProduct(criticalStockLevel: 20);
        var stock = CreateStock(product, quantity: 25);

        stock.Decrease(5);

        Assert.Empty(stock.DomainEvents);
        Assert.Equal(20, stock.Quantity);
    }

    [Fact]
    public void Decrease_below_zero_is_rejected_without_changing_stock()
    {
        var product = CreateProduct(criticalStockLevel: 5);
        var stock = CreateStock(product, quantity: 2);

        Assert.Throws<InsufficientStockException>(() => stock.Decrease(3));

        Assert.Equal(2, stock.Quantity);
        Assert.Empty(stock.DomainEvents);
    }

    private static Product CreateProduct(int criticalStockLevel) =>
        new(Guid.NewGuid(), "TEST-001", "Test product", 1m, criticalStockLevel);

    private static WarehouseStock CreateStock(Product product, int quantity) =>
        new(Guid.NewGuid(), Guid.NewGuid(), product.Id, quantity, product);
}
