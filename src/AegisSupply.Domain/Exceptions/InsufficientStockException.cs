namespace AegisSupply.Domain.Exceptions;

public sealed class InsufficientStockException(Guid productId)
    : Exception($"Insufficient stock for product '{productId}'.")
{
    public Guid ProductId { get; } = productId;
}
