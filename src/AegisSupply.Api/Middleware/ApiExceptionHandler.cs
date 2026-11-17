using AegisSupply.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AegisSupply.Api.Middleware;

internal sealed class ApiExceptionHandler(
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            KeyNotFoundException =>
                (StatusCodes.Status404NotFound, "Not Found", "The requested resource was not found."),
            InsufficientStockException =>
                (StatusCodes.Status409Conflict, "Insufficient Stock", "There is not enough stock to fulfill the order."),
            OrderConcurrencyException =>
                (StatusCodes.Status409Conflict, "Inventory Conflict", exception.Message),
            ArgumentException =>
                (StatusCodes.Status400BadRequest, "Invalid Request", "The request contains invalid values."),
            _ => (0, string.Empty, string.Empty)
        };

        if (statusCode == 0)
            return false;

        logger.LogWarning(exception, "Handled API exception with status {StatusCode}.", statusCode);
        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path
            },
            cancellationToken);

        return true;
    }
}
