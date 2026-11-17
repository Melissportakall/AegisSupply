namespace AegisSupply.Api.Contracts.Orders;

/// <summary>Order details returned by the API.</summary>
public sealed record OrderResponse(
    Guid Id,
    Guid WarehouseId,
    DateTimeOffset CreatedAt,
    decimal TotalAmount,
    IReadOnlyList<OrderLineResponse> Lines);

/// <summary>Product quantity and price captured when the order was created.</summary>
public sealed record OrderLineResponse(
    Guid ProductId,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);
