using Newtonsoft.Json;
using OutboxPattern.Application.Commands;
using OutboxPattern.Data;
using OutboxPattern.Data.Repositories;
using OutboxPattern.Domain.Entities;
using OutboxPattern.Domain.Events;
using Serilog;

namespace OutboxPattern.Application.Handlers;

/// <summary>
/// Handles account creation with Outbox Pattern.
/// 
/// This handler demonstrates the core principle of the Outbox Pattern:
/// 1. Create the account in the database
/// 2. Write the event to the Outbox table
/// 3. Commit BOTH in a single transaction
/// 
/// If anything fails, the entire transaction rolls back.
/// Either both succeed or both fail - no inconsistency.
/// </summary>
public interface ICreateAccountCommandHandler
{
    Task<Guid> HandleAsync(CreateAccountCommand command);
}

public class CreateAccountCommandHandler : ICreateAccountCommandHandler
{
    private readonly ApplicationDbContext dbContext;
    private readonly IAccountRepository accountRepository;
    private readonly IOutboxRepository outboxRepository;
    private readonly ILogger logger;

    public CreateAccountCommandHandler(
        ApplicationDbContext dbContext,
        IAccountRepository accountRepository,
        IOutboxRepository outboxRepository,
        ILogger logger)
    {
        this.dbContext = dbContext;
        this.accountRepository = accountRepository;
        this.outboxRepository = outboxRepository;
        this.logger = logger;
    }

    public async Task<Guid> HandleAsync(CreateAccountCommand command)
    {
        logger.Information("Creating account for {Email}", command.Email);

        // Check if account already exists
        var existingAccount = await accountRepository.GetByEmailAsync(command.Email);
        if (existingAccount != null)
        {
            logger.Warning("Account already exists for {Email}", command.Email);
            throw new InvalidOperationException($"Account with email {command.Email} already exists.");
        }

        try
        {
            // Step 1: Create the account
            var account = Account.Create(command.Name, command.Email);
            await accountRepository.AddAsync(account);

            logger.Information("Account created with ID {AccountId}", account.Id);

            // Step 2: Create the domain event
            var domainEvent = new AccountCreatedEvent
            {
                AccountId = account.Id,
                Name = account.Name,
                Email = account.Email,
                CreatedAt = account.CreatedAt
            };

            // Step 3: Write event to Outbox in the SAME transaction
            var outboxEvent = OutboxEvent.Create(
                aggregateType: "Account",
                aggregateId: account.Id.ToString(),
                eventType: "AccountCreated",
                payload: JsonConvert.SerializeObject(domainEvent)
            );

            await outboxRepository.AddAsync(outboxEvent);

            logger.Information("Outbox event created for account {AccountId}", account.Id);

            // Step 4: Save all changes (both account and event are persisted atomically)
            await dbContext.SaveChangesAsync();

            logger.Information("Account creation transaction committed for {AccountId}", account.Id);

            return account.Id;
        }
        catch (Exception ex)
        {
            logger.Error(ex, "Account creation failed for {Email}. Changes rolled back.", command.Email);
            throw;
        }
    }
}
