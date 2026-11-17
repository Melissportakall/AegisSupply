using System.ComponentModel.DataAnnotations;

namespace AegisSupply.Api.Contracts.Orders;

/// <summary>Payload for creating an order against a warehouse's available stock.</summary>
public sealed record CreateOrderRequest
{
    /// <summary>Identifier of the warehouse fulfilling this order.</summary>
    [Required]
    public required Guid WarehouseId { get; init; }

    /// <summary>Products and quantities to reserve from the warehouse.</summary>
    [Required, MinLength(1)]
    public required IReadOnlyList<CreateOrderLineRequest> Lines { get; init; }
}

/// <summary>A product and quantity requested in an order.</summary>
public sealed record CreateOrderLineRequest
{
    /// <summary>Identifier of the requested product.</summary>
    [Required]
    public required Guid ProductId { get; init; }

    /// <summary>Number of units to reserve; must be positive.</summary>
    [Range(1, int.MaxValue)]
    public int Quantity { get; init; }
}
