using System.Globalization;
using System.Text.Json;
using AegisSupply.Domain.Entities;
using AegisSupply.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AegisSupply.Infrastructure.Persistence.Interceptors;

public sealed class OutboxAuditSaveChangesInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } dbContext)
            AddOutboxAndAuditEntries(dbContext);

        return ValueTask.FromResult(result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } dbContext)
        {
            foreach (var entity in dbContext.ChangeTracker.Entries()
                         .Select(entry => entry.Entity)
                         .OfType<IHasDomainEvents>())
            {
                entity.ClearDomainEvents();
            }
        }

        return ValueTask.FromResult(result);
    }

    private static void AddOutboxAndAuditEntries(DbContext dbContext)
    {
        var pendingEntries = dbContext.ChangeTracker.Entries()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(entry => entry.Entity is not OutboxMessage and not AuditLog)
            .ToArray();

        var occurredAt = DateTimeOffset.UtcNow;
        var auditLogs = pendingEntries
            .Select(entry => CreateAuditLog(dbContext, entry, occurredAt))
            .Where(auditLog => auditLog is not null)
            .Cast<AuditLog>()
            .ToArray();

        var eventEntries = dbContext.ChangeTracker.Entries()
            .Select(entry => entry.Entity)
            .OfType<IHasDomainEvents>()
            .SelectMany(entity => entity.DomainEvents.Select(domainEvent => (entity, domainEvent)))
            .ToArray();

        foreach (var (entity, domainEvent) in eventEntries)
        {
            if (domainEvent is not SupplyDisruptionDetectedEvent disruptionEvent)
                throw new InvalidOperationException(
                    $"No outbox mapping is registered for domain event '{domainEvent.GetType().FullName}'.");

            if (dbContext.ChangeTracker.Entries<OutboxMessage>()
                .Any(entry => entry.Entity.Id == domainEvent.EventId))
                continue;

            var persistedEvent = new DisruptionEvent(
                disruptionEvent.EventId,
                disruptionEvent.WarehouseId,
                disruptionEvent.ProductId,
                "CriticalStock",
                disruptionEvent.OccurredAt);
            dbContext.Set<DisruptionEvent>().Add(persistedEvent);
            dbContext.Set<OutboxMessage>().Add(new OutboxMessage(
                disruptionEvent.EventId,
                domainEvent.GetType().FullName!,
                JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
                domainEvent.OccurredAt));
            dbContext.Set<AuditLog>().Add(new AuditLog(
                Guid.NewGuid(),
                nameof(DisruptionEvent),
                disruptionEvent.EventId.ToString(),
                "Added",
                JsonSerializer.Serialize(new
                {
                    disruptionEvent.WarehouseId,
                    disruptionEvent.ProductId,
                    disruptionEvent.RemainingQuantity,
                    disruptionEvent.OccurredAt
                }),
                domainEvent.OccurredAt));
        }

        dbContext.Set<AuditLog>().AddRange(auditLogs);
    }

    private static AuditLog? CreateAuditLog(
        DbContext dbContext,
        EntityEntry entry,
        DateTimeOffset occurredAt)
    {
        var action = entry.State switch
        {
            EntityState.Added => "Added",
            EntityState.Modified => "Modified",
            EntityState.Deleted => "Deleted",
            _ => null
        };
        if (action is null)
            return null;

        var keyValues = entry.Metadata.FindPrimaryKey()?.Properties
            .Select(property => Convert.ToString(
                entry.Property(property.Name).CurrentValue ?? entry.Property(property.Name).OriginalValue,
                CultureInfo.InvariantCulture))
            .Where(value => value is not null)
            .ToArray() ?? [];
        var entityId = string.Join(",", keyValues);

        if (dbContext.ChangeTracker.Entries<AuditLog>().Any(existing =>
                existing.Entity.EntityName == entry.Metadata.ClrType.Name &&
                existing.Entity.EntityId == entityId &&
                existing.Entity.Action == action))
            return null;

        var changes = entry.Properties
            .Where(property => entry.State != EntityState.Modified || property.IsModified)
            .ToDictionary(
                property => property.Metadata.Name,
                property => new
                {
                    Old = Convert.ToString(property.OriginalValue, CultureInfo.InvariantCulture),
                    New = Convert.ToString(property.CurrentValue, CultureInfo.InvariantCulture)
                });

        return new AuditLog(
            Guid.NewGuid(),
            entry.Metadata.ClrType.Name,
            entityId,
            action,
            JsonSerializer.Serialize(changes),
            occurredAt);
    }
}
