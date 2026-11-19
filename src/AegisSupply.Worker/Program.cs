using AegisSupply.Infrastructure;
using AegisSupply.Worker;

var builder = Host.CreateApplicationBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("AegisSupply")
    ?? throw new InvalidOperationException(
        "Connection string 'AegisSupply' is required. Configure it using .NET user-secrets or environment variables.");
if (string.IsNullOrWhiteSpace(builder.Configuration["Gemini:ApiKey"]))
    throw new InvalidOperationException(
        "Gemini API key is required by the disruption resolver. Set Gemini:ApiKey using .NET user-secrets.");

builder.Services.AddAegisSupplyInfrastructure(connectionString, builder.Configuration);
builder.Services.AddHostedService<OutboxPublisherWorker>();
builder.Services.AddHostedService<DisruptionResolverWorker>();

var host = builder.Build();
host.Run();
