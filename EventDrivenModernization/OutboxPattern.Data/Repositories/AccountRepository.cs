using Microsoft.EntityFrameworkCore;
using OutboxPattern.Domain.Entities;

namespace OutboxPattern.Data.Repositories;

/// <summary>
/// Repository for Account aggregate.
/// Handles database operations for accounts.
/// </summary>
public interface IAccountRepository
{
    Task<Account?> GetByIdAsync(Guid id);
    Task<Account?> GetByEmailAsync(string email);
    Task<Account> AddAsync(Account account);
    Task<Account> UpdateAsync(Account account);
    Task<bool> DeleteAsync(Guid id);
    Task<List<Account>> GetAllAsync();
}

public class AccountRepository : IAccountRepository
{
    private readonly ApplicationDbContext context;

    public AccountRepository(ApplicationDbContext context)
    {
        this.context = context;
    }

    public async Task<Account?> GetByIdAsync(Guid id)
    {
        return await context.Accounts.FindAsync(id);
    }

    public async Task<Account?> GetByEmailAsync(string email)
    {
        return await context.Accounts
            .FirstOrDefaultAsync(a => a.Email == email);
    }

    public async Task<Account> AddAsync(Account account)
    {
        await context.Accounts.AddAsync(account);
        return account;
    }

    public async Task<Account> UpdateAsync(Account account)
    {
        context.Accounts.Update(account);
        return await Task.FromResult(account);
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var account = await context.Accounts.FindAsync(id);
        if (account == null) return false;

        context.Accounts.Remove(account);
        return true;
    }

    public async Task<List<Account>> GetAllAsync()
    {
        return await context.Accounts.ToListAsync();
    }
}
