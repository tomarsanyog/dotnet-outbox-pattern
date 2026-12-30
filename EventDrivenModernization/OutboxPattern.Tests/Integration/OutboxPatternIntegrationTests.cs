using Microsoft.EntityFrameworkCore;
using Moq;
using OutboxPattern.Application.Commands;
using OutboxPattern.Application.Handlers;
using OutboxPattern.Application.Services;
using OutboxPattern.Data;
using OutboxPattern.Data.Repositories;
using Serilog;
using Xunit;

namespace OutboxPattern.Tests.Integration;

/// <summary>
/// Integration tests for the Outbox Pattern.
/// Tests the complete flow: Create Account → Write Event to Outbox → Publish Events.
/// </summary>
public class OutboxPatternIntegrationTests : IDisposable
{
    private readonly ApplicationDbContext dbContext;
    private readonly IAccountRepository accountRepository;
    private readonly IOutboxRepository outboxRepository;
    private readonly ICreateAccountCommandHandler commandHandler;
    private readonly IOutboxPublisher outboxPublisher;
    private readonly Mock<ILogger> mockLogger;

    public OutboxPatternIntegrationTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        dbContext = new ApplicationDbContext(options);
        accountRepository = new AccountRepository(dbContext);
        outboxRepository = new OutboxRepository(dbContext);
        mockLogger = new Mock<ILogger>();

        commandHandler = new CreateAccountCommandHandler(
            dbContext,
            accountRepository,
            outboxRepository,
            mockLogger.Object
        );

        outboxPublisher = new OutboxPublisher(outboxRepository, dbContext, mockLogger.Object);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CompleteOutboxFlow_ShouldCreateAccountPublishEvent()
    {
        // Arrange
        var command = new CreateAccountCommand("Jane Smith", "jane@example.com");

        // Act - Step 1: Create account (and outbox event)
        var accountId = await commandHandler.HandleAsync(command);

        // Assert - Account and event created
        var account = await accountRepository.GetByIdAsync(accountId);
        Assert.NotNull(account);
        Assert.Equal("Jane Smith", account.Name);

        var unpublishedEvents = await outboxRepository.GetUnpublishedAsync();
        Assert.Single(unpublishedEvents);
        Assert.Equal("AccountCreated", unpublishedEvents[0].EventType);

        // Act - Step 2: Publish the event
        await outboxPublisher.PublishPendingEventsAsync();

        // Assert - Event should be published
        var publishedEvents = await outboxRepository.GetUnpublishedAsync();
        Assert.Empty(publishedEvents);

        var allEvents = await dbContext.OutboxEvents.ToListAsync();
        Assert.Single(allEvents);
        Assert.True(allEvents[0].IsPublished);
        Assert.NotNull(allEvents[0].PublishedAt);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MultipleAccounts_ShouldCreateMultipleOutboxEvents()
    {
        // Arrange
        var accounts = new[]
        {
            new CreateAccountCommand("User 1", "user1@example.com"),
            new CreateAccountCommand("User 2", "user2@example.com"),
            new CreateAccountCommand("User 3", "user3@example.com")
        };

        // Act - Create all accounts
        var accountIds = new List<Guid>();
        foreach (var command in accounts)
        {
            var id = await commandHandler.HandleAsync(command);
            accountIds.Add(id);
        }

        // Assert - All accounts created
        Assert.Equal(3, accountIds.Count);

        var allAccounts = await accountRepository.GetAllAsync();
        Assert.Equal(3, allAccounts.Count);

        var unpublishedEvents = await outboxRepository.GetUnpublishedAsync();
        Assert.Equal(3, unpublishedEvents.Count);

        // Act - Publish all events
        await outboxPublisher.PublishPendingEventsAsync();

        // Assert - All events published
        var remainingUnpublished = await outboxRepository.GetUnpublishedAsync();
        Assert.Empty(remainingUnpublished);

        var allEvents = await dbContext.OutboxEvents.ToListAsync();
        Assert.Equal(3, allEvents.Count);
        Assert.All(allEvents, e => Assert.True(e.IsPublished));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TransactionRollback_ShouldNotCreateEventIfAccountCreationFails()
    {
        // Arrange
        var command1 = new CreateAccountCommand("User 1", "user@example.com");
        var command2 = new CreateAccountCommand("User 2", "user@example.com"); // Duplicate email

        // Act - Create first account succeeds
        await commandHandler.HandleAsync(command1);

        // Act & Assert - Second account creation fails (duplicate email)
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => commandHandler.HandleAsync(command2)
        );

        // Assert - Only one account and one event in database
        var allAccounts = await accountRepository.GetAllAsync();
        Assert.Single(allAccounts);

        var allEvents = await dbContext.OutboxEvents.ToListAsync();
        Assert.Single(allEvents);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PublishBatch_ShouldRespectBatchSize()
    {
        // Arrange - Create 150 events
        for (int i = 0; i < 150; i++)
        {
            var command = new CreateAccountCommand($"User {i}", $"user{i}@example.com");
            await commandHandler.HandleAsync(command);
        }

        // Verify 150 unpublished events
        var allUnpublished = await dbContext.OutboxEvents
            .Where(e => e.PublishedAt == null)
            .ToListAsync();
        Assert.Equal(150, allUnpublished.Count);

        // Act - Publish in batches (batch size is 100, so this needs multiple calls)
        await outboxPublisher.PublishPendingEventsAsync();  // Publishes first 100

        // Check remaining
        var afterFirstBatch = await dbContext.OutboxEvents
            .Where(e => e.PublishedAt == null)
            .ToListAsync();
        Assert.Equal(50, afterFirstBatch.Count);  // 50 remaining

        // Publish the rest
        await outboxPublisher.PublishPendingEventsAsync();  // Publishes remaining 50

        // Assert - All should now be published
        var remainingUnpublished = await dbContext.OutboxEvents
            .Where(e => e.PublishedAt == null)
            .ToListAsync();
        Assert.Empty(remainingUnpublished);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EventPayloadShouldBeCorrect()
    {
        // Arrange
        var command = new CreateAccountCommand("John Doe", "john@example.com");

        // Act
        var accountId = await commandHandler.HandleAsync(command);

        // Assert
        var outboxEvent = await dbContext.OutboxEvents.FirstOrDefaultAsync();
        Assert.NotNull(outboxEvent);

        var payload = outboxEvent.Payload;
        Assert.Contains("\"AccountId\"", payload);
        Assert.Contains($"\"{accountId}\"", payload);
        Assert.Contains("\"Name\"", payload);
        Assert.Contains("\"John Doe\"", payload);
        Assert.Contains("\"Email\"", payload);
        Assert.Contains("\"john@example.com\"", payload);
    }

    public void Dispose()
    {
        dbContext?.Dispose();
    }
}
