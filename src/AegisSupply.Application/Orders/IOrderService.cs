namespace AegisSupply.Application.Orders;

public interface IOrderService
{
    Task<OrderResult> CreateAsync(CreateOrderCommand command, CancellationToken cancellationToken);

    Task<OrderResult?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
