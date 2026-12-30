using OutboxPattern.Data;
using OutboxPattern.Data.Repositories;
using Serilog;

namespace OutboxPattern.Application.Services;

/// <summary>
/// Background service that publishes events from the Outbox table.
/// 
/// This is the "background publisher" mentioned in the article.
/// It runs continuously (or on a schedule) and:
/// 1. Polls the Outbox table for unpublished events
/// 2. Publishes them to the message broker (simulated here with logging)
/// 3. Marks them as published
/// 4. Handles retries for failed publishes
/// </summary>
public interface IOutboxPublisher
{
    Task PublishPendingEventsAsync(CancellationToken cancellationToken = default);
}

public class OutboxPublisher : IOutboxPublisher
{
    private readonly IOutboxRepository outboxRepository;
    private readonly ApplicationDbContext dbContext;
    private readonly ILogger logger;
    private const int BatchSize = 100;
    private const int MaxRetries = 3;

    public OutboxPublisher(
        IOutboxRepository outboxRepository,
        ApplicationDbContext dbContext,
        ILogger logger)
    {
        this.outboxRepository = outboxRepository;
        this.dbContext = dbContext;
        this.logger = logger;
    }

    /// <summary>
    /// Publishes all unpublished events from the Outbox table.
    /// This method should be called periodically by a background service or scheduled job.
    /// </summary>
    public async Task PublishPendingEventsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            logger.Information("Starting Outbox event publishing");

            var unpublishedEvents = await outboxRepository.GetUnpublishedAsync(BatchSize);

            if (!unpublishedEvents.Any())
            {
                logger.Debug("No unpublished events found in Outbox");
                return;
            }

            logger.Information("Found {Count} unpublished events to publish", unpublishedEvents.Count);

            int successCount = 0;
            int failureCount = 0;

            foreach (var outboxEvent in unpublishedEvents)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    logger.Warning("Outbox publishing cancelled");
                    break;
                }

                try
                {
                    // Simulate publishing to message broker
                    // In production, this would be replaced with actual broker publishing
                    // (e.g., RabbitMQ, Azure Service Bus, Kafka)
                    await PublishEventToBrokerAsync(outboxEvent, cancellationToken);

                    // Mark as published
                    outboxEvent.MarkAsPublished();
                    await outboxRepository.UpdateAsync(outboxEvent);
                    await dbContext.SaveChangesAsync(cancellationToken);

                    logger.Information(
                        "Event published successfully: {EventType} for {AggregateType} {AggregateId}",
                        outboxEvent.EventType,
                        outboxEvent.AggregateType,
                        outboxEvent.AggregateId);

                    successCount++;
                }
                catch (Exception ex)
                {
                    failureCount++;
                    logger.Error(ex,
                        "Failed to publish event: {EventType} for {AggregateType} {AggregateId}",
                        outboxEvent.EventType,
                        outboxEvent.AggregateType,
                        outboxEvent.AggregateId);

                    // In production, implement retry logic with exponential backoff
                    // For now, we just log the failure
                }
            }

            logger.Information(
                "Outbox publishing completed. Success: {SuccessCount}, Failed: {FailureCount}",
                successCount,
                failureCount);
        }
        catch (Exception ex)
        {
            logger.Error(ex, "Critical error in Outbox publishing");
            throw;
        }
    }

    /// <summary>
    /// Simulates publishing an event to the message broker.
    /// In production, this would publish to RabbitMQ, Azure Service Bus, etc.
    /// </summary>
    private async Task PublishEventToBrokerAsync(
        OutboxPattern.Domain.Entities.OutboxEvent outboxEvent,
        CancellationToken cancellationToken)
    {
        // Simulate message broker publish
        // In real implementation, replace with actual broker client
        await Task.Delay(100, cancellationToken); // Simulate network call

        logger.Debug(
            "Event published to broker - Type: {EventType}, Aggregate: {AggregateType}/{AggregateId}",
            outboxEvent.EventType,
            outboxEvent.AggregateType,
            outboxEvent.AggregateId);
    }

    /// <summary>
    /// Cleans up old published events to manage database growth.
    /// Should be called periodically (e.g., weekly).
    /// </summary>
    public async Task CleanupOldPublishedEventsAsync(int daysToKeep = 30)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);
        var deletedCount = await outboxRepository.DeletePublishedAsync(cutoffDate);

        logger.Information(
            "Cleaned up {DeletedCount} old published events (older than {CutoffDate})",
            deletedCount,
            cutoffDate);
    }
}
