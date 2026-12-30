using Microsoft.EntityFrameworkCore;
using Moq;
using OutboxPattern.Application.Services;
using OutboxPattern.Data;
using OutboxPattern.Data.Repositories;
using OutboxPattern.Domain.Entities;
using Serilog;
using Xunit;

namespace OutboxPattern.Tests.Unit;

/// <summary>
/// Unit tests for OutboxPublisher.
/// Tests the core logic of publishing events from the Outbox table.
/// </summary>
public class OutboxPublisherTests : IDisposable
{
    private readonly ApplicationDbContext dbContext;
    private readonly IOutboxRepository outboxRepository;
    private readonly OutboxPublisher publisher;
    private readonly Mock<ILogger> mockLogger;

    public OutboxPublisherTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        dbContext = new ApplicationDbContext(options);
        outboxRepository = new OutboxRepository(dbContext);
        mockLogger = new Mock<ILogger>();

        publisher = new OutboxPublisher(outboxRepository, dbContext, mockLogger.Object);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task PublishPendingEventsAsync_WithNoEvents_ShouldCompleteSuccessfully()
    {
        // Act
        await publisher.PublishPendingEventsAsync();

        // Assert - Just verify no exception was thrown and logger was called
        mockLogger.Verify(
            l => l.Information("Starting Outbox event publishing"),
            Times.Once
        );
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task PublishPendingEventsAsync_ShouldMarkEventsAsPublished()
    {
        // Arrange
        var outboxEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountCreated",
            payload: "{}"
        );

        await outboxRepository.AddAsync(outboxEvent);
        await dbContext.SaveChangesAsync();

        // Act
        await publisher.PublishPendingEventsAsync();

        // Assert
        var publishedEvent = await dbContext.OutboxEvents.FindAsync(outboxEvent.Id);
        Assert.NotNull(publishedEvent);
        Assert.NotNull(publishedEvent.PublishedAt);
        Assert.True(publishedEvent.IsPublished);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task PublishPendingEventsAsync_WithMultipleEvents_ShouldPublishAll()
    {
        // Arrange
        for (int i = 0; i < 5; i++)
        {
            var outboxEvent = OutboxEvent.Create(
                aggregateType: "Account",
                aggregateId: Guid.NewGuid().ToString(),
                eventType: "AccountCreated",
                payload: "{}"
            );
            await outboxRepository.AddAsync(outboxEvent);
        }
        await dbContext.SaveChangesAsync();

        // Act
        await publisher.PublishPendingEventsAsync();

        // Assert
        var unpublishedEvents = await outboxRepository.GetUnpublishedAsync();
        Assert.Empty(unpublishedEvents);

        var allEvents = await dbContext.OutboxEvents.ToListAsync();
        Assert.Equal(5, allEvents.Count);
        Assert.All(allEvents, e => Assert.True(e.IsPublished));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CleanupOldPublishedEventsAsync_ShouldDeleteOnlyOldEvents()
    {
        // Arrange
        // Create an old published event
        var oldEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountCreated",
            payload: "{}"
        );
        oldEvent.PublishedAt = DateTime.UtcNow.AddDays(-31);

        // Create a recent published event
        var recentEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountCreated",
            payload: "{}"
        );
        recentEvent.PublishedAt = DateTime.UtcNow.AddDays(-1);

        await outboxRepository.AddAsync(oldEvent);
        await outboxRepository.AddAsync(recentEvent);
        await dbContext.SaveChangesAsync();

        // Act
        await publisher.CleanupOldPublishedEventsAsync(daysToKeep: 30);

        // Assert
        var remainingEvents = await dbContext.OutboxEvents.ToListAsync();
        Assert.Single(remainingEvents);
        Assert.Equal(recentEvent.Id, remainingEvents[0].Id);
    }

    public void Dispose()
    {
        dbContext?.Dispose();
    }
}
