

using Microsoft.EntityFrameworkCore;
using OutboxPattern.Domain.Entities;

namespace OutboxPattern.Data.Repositories;

/// <summary>
/// Repository for Outbox Event aggregate.
/// Manages events waiting to be published to the message broker.
/// </summary>
public interface IOutboxRepository
{
    Task<OutboxEvent> AddAsync(OutboxEvent outboxEvent);
    Task<List<OutboxEvent>> GetUnpublishedAsync(int batchSize = 100);
    Task<OutboxEvent?> GetByIdAsync(long id);
    Task UpdateAsync(OutboxEvent outboxEvent);
    Task<int> DeletePublishedAsync(DateTime olderThan);
}

public class OutboxRepository : IOutboxRepository
{
    private readonly ApplicationDbContext context;

    public OutboxRepository(ApplicationDbContext context)
    {
        this.context = context;
    }

    public async Task<OutboxEvent> AddAsync(OutboxEvent outboxEvent)
    {
        await context.OutboxEvents.AddAsync(outboxEvent);
        return outboxEvent;
    }

    public async Task<List<OutboxEvent>> GetUnpublishedAsync(int batchSize = 100)
    {
        return await context.OutboxEvents
            .Where(o => o.PublishedAt == null)
            .OrderBy(o => o.CreatedAt)
            .Take(batchSize)
            .ToListAsync();
    }

    public async Task<OutboxEvent?> GetByIdAsync(long id)
    {
        return await context.OutboxEvents.FindAsync(id);
    }

    public async Task UpdateAsync(OutboxEvent outboxEvent)
    {
        context.OutboxEvents.Update(outboxEvent);
        await Task.CompletedTask;
    }

    public async Task<int> DeletePublishedAsync(DateTime olderThan)
    {
        var eventsToDelete = await context.OutboxEvents
            .Where(o => o.PublishedAt.HasValue && o.PublishedAt < olderThan)
            .ToListAsync();

        if (eventsToDelete.Count == 0) return 0;

        context.OutboxEvents.RemoveRange(eventsToDelete);
        await context.SaveChangesAsync();

        return eventsToDelete.Count;
    }
}
