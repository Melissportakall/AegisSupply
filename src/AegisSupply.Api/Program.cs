using System.Threading.RateLimiting;
using AegisSupply.Api.Middleware;
using AegisSupply.Infrastructure;
using AegisSupply.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("AegisSupply")
    ?? throw new InvalidOperationException(
        "Connection string 'AegisSupply' is required. Configure it with .NET user-secrets or an environment variable.");

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddAegisSupplyInfrastructure(connectionString, builder.Configuration);
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddRateLimiter(options =>
{
    options.AddTokenBucketLimiter("api", limiter =>
    {
        limiter.TokenLimit = 100;
        limiter.TokensPerPeriod = 100;
        limiter.ReplenishmentPeriod = TimeSpan.FromSeconds(1);
        limiter.QueueLimit = 0;
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiter.AutoReplenishment = true;
    });

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.Headers.RetryAfter = "1";
        context.HttpContext.Response.ContentType = "application/problem+json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too Many Requests",
                Detail = "The request limit has been reached. Try again later.",
                Instance = context.HttpContext.Request.Path
            },
            cancellationToken);
    };
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync(CancellationToken.None);
    app.MapOpenApi();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();
app.MapControllers().RequireRateLimiting("api");
app.Run();

public partial class Program
{
}
