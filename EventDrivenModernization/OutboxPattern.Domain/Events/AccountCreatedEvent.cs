namespace OutboxPattern.Domain.Events;

/// <summary>
/// Domain event published when a new account is created.
/// This event is written to the Outbox table in the same transaction as the account creation.
/// </summary>
public class AccountCreatedEvent
{
    public Guid AccountId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}