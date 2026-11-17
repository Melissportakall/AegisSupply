namespace AegisSupply.Application.Orders;

public sealed record OrderResult(
    Guid Id,
    Guid WarehouseId,
    DateTimeOffset CreatedAt,
    decimal TotalAmount,
    IReadOnlyList<OrderLineResult> Lines);

public sealed record OrderLineResult(
    Guid ProductId,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);
