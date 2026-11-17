using AegisSupply.Api.Contracts.Orders;
using AegisSupply.Application.Orders;
using Microsoft.AspNetCore.Mvc;

namespace AegisSupply.Api.Controllers;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(IOrderService orderService) : ControllerBase
{
    /// <summary>Creates an order and atomically reserves its inventory.</summary>
    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderResponse>> Create(
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateOrderCommand(
            request.WarehouseId,
            request.Lines.Select(line => new CreateOrderLine(line.ProductId, line.Quantity)).ToArray());
        var result = await orderService.CreateAsync(command, cancellationToken);
        var response = ToResponse(result);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    /// <summary>Returns an order by its identifier.</summary>
    [HttpGet("{id:guid}", Name = nameof(GetById))]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await orderService.GetByIdAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(ToResponse(result));
    }

    private static OrderResponse ToResponse(OrderResult result) =>
        new(
            result.Id,
            result.WarehouseId,
            result.CreatedAt,
            result.TotalAmount,
            result.Lines.Select(line =>
                new OrderLineResponse(line.ProductId, line.Quantity, line.UnitPrice, line.LineTotal)).ToArray());
}
