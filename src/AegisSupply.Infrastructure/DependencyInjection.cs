using AegisSupply.Application.Disruptions;
using AegisSupply.Application.Messaging;
using AegisSupply.Application.Orders;
using AegisSupply.Infrastructure.Messaging;
using AegisSupply.Infrastructure.Persistence;
using AegisSupply.Infrastructure.Persistence.Interceptors;
using AegisSupply.Infrastructure.Persistence.Seeding;
using AegisSupply.Infrastructure.Services;
using GenerativeAI;
using Microsoft.Extensions.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;

namespace AegisSupply.Infrastructure;

public static class DependencyInjection
{
    private const string GeminiHttpClientName = "Gemini";

    public static IServiceCollection AddAegisSupplyInfrastructure(
        this IServiceCollection services,
        string connectionString,
        IConfiguration configuration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var geminiAttemptTimeoutSeconds =
            configuration.GetValue<int?>("Gemini:Http:AttemptTimeoutSeconds") ?? 60;
        var geminiTotalRequestTimeoutSeconds =
            configuration.GetValue<int?>("Gemini:Http:TotalRequestTimeoutSeconds") ?? 75;
        if (geminiAttemptTimeoutSeconds <= 0 ||
            geminiTotalRequestTimeoutSeconds < geminiAttemptTimeoutSeconds)
        {
            throw new InvalidOperationException(
                "Gemini HTTP timeouts must be positive, and total request timeout must be at least the attempt timeout.");
        }

        services.AddSingleton<OutboxAuditSaveChangesInterceptor>();
        services.AddDbContextPool<AegisSupplyDbContext>((serviceProvider, options) =>
            options.UseNpgsql(
                    connectionString,
                    postgres => postgres.UseNetTopologySuite().UseVector())
                .AddInterceptors(serviceProvider.GetRequiredService<OutboxAuditSaveChangesInterceptor>()));
        services.AddHttpClient(GeminiHttpClientName, client =>
            client.Timeout = Timeout.InfiniteTimeSpan)
            .AddStandardResilienceHandler(options =>
            {
                options.Retry.DisableForUnsafeHttpMethods();
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(geminiAttemptTimeoutSeconds);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(geminiTotalRequestTimeoutSeconds);
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(
                    Math.Max(TimeSpan.FromMinutes(2).TotalSeconds, geminiAttemptTimeoutSeconds * 2d));
            });
        services.AddSingleton<IChatClient>(serviceProvider =>
        {
            var apiKey = configuration["Gemini:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException(
                    "Gemini API key is required. Set Gemini:ApiKey with .NET user-secrets.");

            var httpClient = serviceProvider.GetRequiredService<IHttpClientFactory>()
                .CreateClient(GeminiHttpClientName);
            var model = new GenerativeModel(
                apiKey,
                "gemini-3.5-flash-lite",
                httpClient: httpClient,
                logger: serviceProvider.GetRequiredService<ILogger<GeminiChatClient>>());
            model.EnableAutomaticContinuation = true;
            model.MaxContinuations = 1;
            model.FunctionCallingBehaviour.AutoCallFunction = false;
            model.FunctionCallingBehaviour.AutoReplyFunction = false;
            return new GeminiChatClient(model, httpClient);
        });
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(serviceProvider =>
        {
            var apiKey = configuration["Gemini:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException(
                    "Gemini API key is required. Set Gemini:ApiKey with .NET user-secrets.");

            var httpClient = serviceProvider.GetRequiredService<IHttpClientFactory>()
                .CreateClient(GeminiHttpClientName);
            var model = new EmbeddingModel(
                apiKey,
                GoogleAIModels.GeminiEmbedding,
                httpClient,
                serviceProvider.GetRequiredService<ILogger<GeminiEmbeddingGenerator>>());
            return new GeminiEmbeddingGenerator(model, httpClient);
        });
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<ISpatialAnalysisService, SpatialAnalysisService>();
        services.AddScoped<IContractIngestionService, ContractIngestionService>();
        services.AddScoped<IContractClauseSearch, ContractClauseSearchService>();
        services.AddScoped<IResolutionProposalService, ResolutionProposalService>();
        services.AddScoped<OutboxBatchPublisher>();
        services.AddScoped<DatabaseInitializer>();
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton<RabbitMqEventPublisher>();
        services.AddSingleton<IOutboxMessagePublisher>(serviceProvider =>
            serviceProvider.GetRequiredService<RabbitMqEventPublisher>());

        return services;
    }
}
