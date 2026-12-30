namespace OutboxPattern.Domain.Entities;

/// <summary>
/// Represents a customer account in the system.
/// Used to demonstrate the Outbox Pattern for transactional event publishing.
/// </summary>
public class Account
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }

    public static Account Create(string name, string email)
    {
        return new Account
        {
            Id = Guid.NewGuid(),
            Name = name,
            Email = email,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };
    }
}
