using AegisSupply.Application.Messaging;
using AegisSupply.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AegisSupply.Infrastructure.Persistence;

public sealed class OutboxBatchPublisher(
    AegisSupplyDbContext dbContext,
    IOutboxMessagePublisher messagePublisher,
    ILogger<OutboxBatchPublisher> logger)
{
    private const int BatchSize = 50;
    private static readonly TimeSpan ClaimDuration = TimeSpan.FromMinutes(2);

    public async Task<int> PublishBatchAsync(CancellationToken cancellationToken)
    {
        var messages = await ClaimBatchAsync(cancellationToken);
        foreach (var message in messages)
        {
            try
            {
                await messagePublisher.PublishAsync(message.Id, message.Payload, cancellationToken);
                message.MarkProcessed(DateTimeOffset.UtcNow);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                var retrySeconds = Math.Min(300, 1 << Math.Min(message.Attempts, 8));
                var retryAfter = DateTimeOffset.UtcNow.AddSeconds(retrySeconds + Random.Shared.Next(0, 5));
                message.RecordFailure(exception.Message, retryAfter);
                logger.LogError(
                    exception,
                    "Failed to publish outbox message {MessageId}; retry scheduled at {RetryAfter}.",
                    message.Id,
                    retryAfter);
            }
        }

        if (messages.Count > 0)
            await dbContext.SaveChangesAsync(cancellationToken);

        return messages.Count;
    }

    private async Task<List<OutboxMessage>> ClaimBatchAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var messages = await dbContext.OutboxMessages
            .FromSqlInterpolated($"""
                SELECT * FROM "OutboxMessages"
                WHERE "ProcessedAt" IS NULL
                  AND ("LockedUntil" IS NULL OR "LockedUntil" <= {now})
                ORDER BY "OccurredAt"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
            message.Claim(now.Add(ClaimDuration));

        if (messages.Count > 0)
            await dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return messages;
    }
}
