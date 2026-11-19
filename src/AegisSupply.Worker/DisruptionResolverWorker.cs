using System.Text.Json;
using AegisSupply.Application.Disruptions;
using AegisSupply.Domain.Events;
using AegisSupply.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AegisSupply.Worker;

public sealed class DisruptionResolverWorker(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<DisruptionResolverWorker> logger) : BackgroundService
{
    private const ushort PrefetchCount = 8;
    private const int CandidateLimit = 10;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.UserName) || string.IsNullOrWhiteSpace(settings.Password))
            throw new InvalidOperationException(
                "RabbitMQ credentials must be configured using RabbitMQ:UserName and RabbitMQ:Password.");

        var factory = new ConnectionFactory
        {
            HostName = settings.HostName,
            Port = settings.Port,
            UserName = settings.UserName,
            Password = settings.Password,
            VirtualHost = settings.VirtualHost,
            AutomaticRecoveryEnabled = true,
            ConsumerDispatchConcurrency = 1
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await DeclareTopologyAsync(channel, stoppingToken);
        await channel.BasicQosAsync(0, PrefetchCount, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                var disruption = JsonSerializer.Deserialize<SupplyDisruptionDetectedEvent>(delivery.Body.Span)
                    ?? throw new JsonException("Disruption event payload was empty.");
                await ResolveAsync(disruption, stoppingToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Failed to resolve disruption message {MessageId}; requesting broker redelivery.",
                    delivery.BasicProperties.MessageId);
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            MessagingTopology.DisruptionQueue,
            autoAck: false,
            consumer,
            stoppingToken);
        logger.LogInformation(
            "Disruption resolver is listening on {Queue} with prefetch {PrefetchCount}.",
            MessagingTopology.DisruptionQueue,
            PrefetchCount);

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    private async Task ResolveAsync(
        SupplyDisruptionDetectedEvent disruption,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var spatialAnalysis = scope.ServiceProvider.GetRequiredService<ISpatialAnalysisService>();
        var candidates = await spatialAnalysis.FindNearestCandidatesAsync(
            disruption.WarehouseId,
            disruption.ProductId,
            CandidateLimit,
            cancellationToken);
        var proposals = await scope.ServiceProvider
            .GetRequiredService<IResolutionProposalService>()
            .GenerateAndSaveAsync(disruption, candidates, cancellationToken);

        logger.LogInformation(
            "Disruption {EventId} for product {ProductId} at warehouse {WarehouseId} has {CandidateCount} nearby candidates and saved {ProposalCount} proposals: {Candidates}.",
            disruption.EventId,
            disruption.ProductId,
            disruption.WarehouseId,
            candidates.Count,
            proposals,
            string.Join(", ", candidates.Select(candidate =>
                $"{candidate.Type}:{candidate.Name} ({candidate.DistanceMeters:F0} m)")));
    }

    private static async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            MessagingTopology.Exchange,
            ExchangeType.Direct,
            durable: true,
            cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            MessagingTopology.DeadLetterExchange,
            ExchangeType.Direct,
            durable: true,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            MessagingTopology.DeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            MessagingTopology.DeadLetterQueue,
            MessagingTopology.DeadLetterExchange,
            MessagingTopology.DeadLetterRoutingKey,
            cancellationToken: cancellationToken);

        var queueArguments = new Dictionary<string, object?>
        {
            ["x-queue-type"] = "quorum",
            ["x-delivery-limit"] = MessagingTopology.DeliveryLimit,
            ["x-dead-letter-exchange"] = MessagingTopology.DeadLetterExchange,
            ["x-dead-letter-routing-key"] = MessagingTopology.DeadLetterRoutingKey
        };
        await channel.QueueDeclareAsync(
            MessagingTopology.DisruptionQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: queueArguments,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            MessagingTopology.DisruptionQueue,
            MessagingTopology.Exchange,
            MessagingTopology.DisruptionRoutingKey,
            cancellationToken: cancellationToken);
    }
}
