namespace OutboxPattern.Application.Commands;

/// <summary>
/// Command to create a new account.
/// This command is handled by CreateAccountCommandHandler.
/// </summary>
public class CreateAccountCommand
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    public CreateAccountCommand(string name, string email)
    {
        Name = name;
        Email = email;
    }
}
