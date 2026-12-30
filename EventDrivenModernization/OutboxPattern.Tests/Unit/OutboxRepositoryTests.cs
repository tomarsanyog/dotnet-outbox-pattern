using Microsoft.EntityFrameworkCore;
using OutboxPattern.Data;
using OutboxPattern.Data.Repositories;
using OutboxPattern.Domain.Entities;
using Serilog;
using Xunit;

namespace OutboxPattern.Tests.Unit;

/// <summary>
/// Unit tests for the OutboxRepository.
/// Tests the core repository functionality for Outbox event management.
/// </summary>
public class OutboxRepositoryTests : IDisposable
{
    private readonly ApplicationDbContext dbContext;
    private readonly OutboxRepository repository;

    public OutboxRepositoryTests()
    {
        // Use in-memory database for testing
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        dbContext = new ApplicationDbContext(options);
        repository = new OutboxRepository(dbContext);

        // Initialize logger
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console()
            .CreateLogger();
    }

    [Fact]
    public async Task AddAsync_ShouldAddEventToDatabase()
    {
        // Arrange
        var outboxEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountCreated",
            payload: "{\"Name\": \"Test\"}"
        );

        // Act
        await repository.AddAsync(outboxEvent);
        await dbContext.SaveChangesAsync();

        // Assert
        var savedEvent = await dbContext.OutboxEvents.FindAsync(outboxEvent.Id);
        Assert.NotNull(savedEvent);
        Assert.Equal("AccountCreated", savedEvent.EventType);
        Assert.Null(savedEvent.PublishedAt);
    }

    [Fact]
    public async Task GetUnpublishedAsync_ShouldReturnOnlyUnpublishedEvents()
    {
        // Arrange
        var unpublishedEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountCreated",
            payload: "{}"
        );

        var publishedEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountUpdated",
            payload: "{}"
        );
        publishedEvent.MarkAsPublished();

        await repository.AddAsync(unpublishedEvent);
        await repository.AddAsync(publishedEvent);
        await dbContext.SaveChangesAsync();

        // Act
        var unpublished = await repository.GetUnpublishedAsync();

        // Assert
        Assert.Single(unpublished);
        Assert.Equal(unpublishedEvent.Id, unpublished[0].Id);
        Assert.Equal("AccountCreated", unpublished[0].EventType);
    }

    [Fact]
    public async Task UpdateAsync_ShouldMarkEventAsPublished()
    {
        // Arrange
        var outboxEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountCreated",
            payload: "{}"
        );

        await repository.AddAsync(outboxEvent);
        await dbContext.SaveChangesAsync();

        // Act
        outboxEvent.MarkAsPublished();
        await repository.UpdateAsync(outboxEvent);
        await dbContext.SaveChangesAsync();

        // Assert
        var updatedEvent = await dbContext.OutboxEvents.FindAsync(outboxEvent.Id);
        Assert.NotNull(updatedEvent);
        Assert.NotNull(updatedEvent.PublishedAt);
        Assert.True(updatedEvent.IsPublished);
    }

    [Fact]
    public async Task DeletePublishedAsync_ShouldOnlyDeleteOldPublishedEvents()
    {
        // Arrange
        var oldPublishedEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountCreated",
            payload: "{}"
        );
        oldPublishedEvent.MarkAsPublished();

        var recentPublishedEvent = OutboxEvent.Create(
            aggregateType: "Account",
            aggregateId: Guid.NewGuid().ToString(),
            eventType: "AccountUpdated",
            payload: "{}"
        );
        recentPublishedEvent.MarkAsPublished();

        await repository.AddAsync(oldPublishedEvent);
        await repository.AddAsync(recentPublishedEvent);
        await dbContext.SaveChangesAsync();

        // Simulate old event by setting old date
        oldPublishedEvent.PublishedAt = DateTime.UtcNow.AddDays(-31);
        await repository.UpdateAsync(oldPublishedEvent);
        await dbContext.SaveChangesAsync();

        // Act
        var deletedCount = await repository.DeletePublishedAsync(DateTime.UtcNow.AddDays(-30));

        // Assert
        Assert.Equal(1, deletedCount);
        var remaining = await dbContext.OutboxEvents.ToListAsync();
        Assert.Single(remaining);
        Assert.Equal(recentPublishedEvent.Id, remaining[0].Id);
    }

    public void Dispose()
    {
        dbContext?.Dispose();
    }
}
