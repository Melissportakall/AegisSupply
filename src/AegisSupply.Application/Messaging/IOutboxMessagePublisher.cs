namespace AegisSupply.Application.Messaging;

public interface IOutboxMessagePublisher
{
    Task PublishAsync(
        Guid messageId,
        string payload,
        CancellationToken cancellationToken);
}
