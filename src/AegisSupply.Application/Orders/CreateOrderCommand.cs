namespace AegisSupply.Application.Orders;

public sealed record CreateOrderCommand(
    Guid WarehouseId,
    IReadOnlyList<CreateOrderLine> Lines);

public sealed record CreateOrderLine(
    Guid ProductId,
    int Quantity);
