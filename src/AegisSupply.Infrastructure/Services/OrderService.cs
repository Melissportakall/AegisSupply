using AegisSupply.Application.Orders;
using AegisSupply.Domain.Entities;
using AegisSupply.Domain.Exceptions;
using AegisSupply.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AegisSupply.Infrastructure.Services;

public sealed class OrderService(
    AegisSupplyDbContext dbContext,
    ILogger<OrderService> logger) : IOrderService
{
    private const int MaxConcurrencyRetries = 5;

    public async Task<OrderResult> CreateAsync(
        CreateOrderCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Lines);
        if (command.WarehouseId == Guid.Empty)
            throw new ArgumentException("A warehouse identifier is required.", nameof(command));
        if (command.Lines.Count == 0)
            throw new ArgumentException("At least one order line is required.", nameof(command));
        if (command.Lines.Any(line => line.ProductId == Guid.Empty || line.Quantity <= 0))
            throw new ArgumentException("Every order line must have a product identifier and a positive quantity.", nameof(command));
        if (command.Lines.Select(line => line.ProductId).Distinct().Count() != command.Lines.Count)
            throw new ArgumentException("A product can appear only once in an order.", nameof(command));

        for (var retry = 0; ; retry++)
        {
            try
            {
                return await CreateOnceAsync(command, cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception) when (retry < MaxConcurrencyRetries)
            {
                dbContext.ChangeTracker.Clear();
                var exponentialDelay = Math.Min(500, 25 * (1 << retry));
                var delay = TimeSpan.FromMilliseconds(exponentialDelay + Random.Shared.Next(0, 50));
                logger.LogWarning(
                    exception,
                    "Inventory concurrency conflict; retry {Retry} of {MaxRetries} after {DelayMs} ms.",
                    retry + 1,
                    MaxConcurrencyRetries,
                    delay.TotalMilliseconds);
                await Task.Delay(delay, cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                dbContext.ChangeTracker.Clear();
                throw new OrderConcurrencyException(exception);
            }
        }
    }

    public async Task<OrderResult?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var order = await dbContext.Orders
            .AsNoTracking()
            .Include(candidate => candidate.Lines)
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);

        return order is null ? null : ToResult(order);
    }

    private async Task<OrderResult> CreateOnceAsync(
        CreateOrderCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var warehouseExists = await dbContext.Warehouses
            .AsNoTracking()
            .AnyAsync(warehouse => warehouse.Id == command.WarehouseId, cancellationToken);
        if (!warehouseExists)
            throw new KeyNotFoundException("Warehouse not found.");

        var productIds = command.Lines.Select(line => line.ProductId).ToArray();
        var stocks = await dbContext.WarehouseStocks
            .Include(stock => stock.Product)
            .Where(stock => stock.WarehouseId == command.WarehouseId && productIds.Contains(stock.ProductId))
            .ToListAsync(cancellationToken);
        if (stocks.Count != command.Lines.Count)
            throw new KeyNotFoundException("One or more products are not stocked at this warehouse.");

        var stocksByProductId = stocks.ToDictionary(stock => stock.ProductId);
        var orderLines = new List<OrderLine>(command.Lines.Count);
        foreach (var requestedLine in command.Lines)
        {
            var stock = stocksByProductId[requestedLine.ProductId];
            stock.Decrease(requestedLine.Quantity);
            orderLines.Add(new OrderLine(
                Guid.NewGuid(),
                requestedLine.ProductId,
                requestedLine.Quantity,
                stock.Product.UnitPrice));
        }

        var order = new Order(Guid.NewGuid(), command.WarehouseId, DateTimeOffset.UtcNow, orderLines);
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToResult(order);
    }

    private static OrderResult ToResult(Order order)
    {
        var lines = order.Lines
            .Select(line => new OrderLineResult(
                line.ProductId,
                line.Quantity,
                line.UnitPrice,
                line.UnitPrice * line.Quantity))
            .ToArray();

        return new OrderResult(
            order.Id,
            order.WarehouseId,
            order.CreatedAt,
            lines.Sum(line => line.LineTotal),
            lines);
    }
}
