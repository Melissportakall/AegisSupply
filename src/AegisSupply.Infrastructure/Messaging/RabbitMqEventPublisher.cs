using System.Text;
using AegisSupply.Application.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace AegisSupply.Infrastructure.Messaging;

public sealed class RabbitMqEventPublisher(
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqEventPublisher> logger) : IOutboxMessagePublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(
        Guid messageId,
        string payload,
        CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);

        var properties = new BasicProperties
        {
            MessageId = messageId.ToString(),
            ContentType = "application/json",
            Persistent = true
        };
        var body = Encoding.UTF8.GetBytes(payload);
        await _channel!.BasicPublishAsync(
            MessagingTopology.Exchange,
            MessagingTopology.DisruptionRoutingKey,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
            await _channel.DisposeAsync();
        if (_connection is not null)
            await _connection.DisposeAsync();
        _initializationLock.Dispose();
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
            return;

        await _initializationLock.WaitAsync(cancellationToken);
        try
        {
            if (_channel is { IsOpen: true })
                return;

            var settings = options.Value;
            if (string.IsNullOrWhiteSpace(settings.UserName) || string.IsNullOrWhiteSpace(settings.Password))
                throw new InvalidOperationException(
                    "RabbitMQ credentials must be provided using RabbitMQ:UserName and RabbitMQ:Password configuration.");

            var factory = new ConnectionFactory
            {
                HostName = settings.HostName,
                Port = settings.Port,
                UserName = settings.UserName,
                Password = settings.Password,
                VirtualHost = settings.VirtualHost,
                AutomaticRecoveryEnabled = true
            };

            _connection ??= await factory.CreateConnectionAsync(cancellationToken);
            _channel = await _connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                cancellationToken);
            await _channel.ExchangeDeclareAsync(
                MessagingTopology.Exchange,
                ExchangeType.Direct,
                durable: true,
                cancellationToken: cancellationToken);
            logger.LogInformation("Connected to RabbitMQ at {HostName}:{Port}.", settings.HostName, settings.Port);
        }
        finally
        {
            _initializationLock.Release();
        }
    }
}
