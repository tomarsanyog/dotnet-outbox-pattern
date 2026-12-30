using Microsoft.EntityFrameworkCore;
using Moq;
using OutboxPattern.Application.Commands;
using OutboxPattern.Application.Handlers;
using OutboxPattern.Data;
using OutboxPattern.Data.Repositories;
using Serilog;
using Xunit;

namespace OutboxPattern.Tests.Unit;

/// <summary>
/// Unit tests for CreateAccountCommandHandler.
/// Tests the core logic of creating an account and writing to the Outbox in a transaction.
/// </summary>
public class CreateAccountCommandHandlerTests : IDisposable
{
    private readonly ApplicationDbContext dbContext;
    private readonly IAccountRepository accountRepository;
    private readonly IOutboxRepository outboxRepository;
    private readonly CreateAccountCommandHandler handler;
    private readonly Mock<ILogger> mockLogger;

    public CreateAccountCommandHandlerTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        dbContext = new ApplicationDbContext(options);
        accountRepository = new AccountRepository(dbContext);
        outboxRepository = new OutboxRepository(dbContext);
        mockLogger = new Mock<ILogger>();

        handler = new CreateAccountCommandHandler(
            dbContext,
            accountRepository,
            outboxRepository,
            mockLogger.Object
        );
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task HandleAsync_WithValidCommand_ShouldCreateAccountAndOutboxEvent()
    {
        // Arrange
        var command = new CreateAccountCommand("John Doe", "john@example.com");

        // Act
        var accountId = await handler.HandleAsync(command);

        // Assert
        Assert.NotEqual(Guid.Empty, accountId);

        // Verify account was created
        var account = await accountRepository.GetByIdAsync(accountId);
        Assert.NotNull(account);
        Assert.Equal("John Doe", account.Name);
        Assert.Equal("john@example.com", account.Email);

        // Verify outbox event was created
        var outboxEvents = await outboxRepository.GetUnpublishedAsync();
        Assert.Single(outboxEvents);
        Assert.Equal("AccountCreated", outboxEvents[0].EventType);
        Assert.Equal(accountId.ToString(), outboxEvents[0].AggregateId);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task HandleAsync_WithDuplicateEmail_ShouldThrowException()
    {
        // Arrange
        var command1 = new CreateAccountCommand("John Doe", "john@example.com");
        var command2 = new CreateAccountCommand("Jane Doe", "john@example.com");

        // Act & Assert
        await handler.HandleAsync(command1); // First create succeeds

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.HandleAsync(command2) // Second with same email should fail
        );

        Assert.Contains("already exists", ex.Message);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task HandleAsync_ShouldCreateOnlyOneOutboxEventPerAccount()
    {
        // Arrange
        var command = new CreateAccountCommand("John Doe", "john@example.com");

        // Act
        await handler.HandleAsync(command);

        // Assert
        var outboxEvents = await dbContext.OutboxEvents.ToListAsync();
        Assert.Single(outboxEvents);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task HandleAsync_OutboxEventPayloadShouldContainAccountData()
    {
        // Arrange
        var command = new CreateAccountCommand("John Doe", "john@example.com");

        // Act
        var accountId = await handler.HandleAsync(command);

        // Assert
        var outboxEvent = await outboxRepository.GetUnpublishedAsync();
        Assert.Single(outboxEvent);

        var payload = outboxEvent[0].Payload;
        Assert.Contains("AccountId", payload);
        Assert.Contains("John Doe", payload);
        Assert.Contains("john@example.com", payload);
    }

    public void Dispose()
    {
        dbContext?.Dispose();
    }
}
