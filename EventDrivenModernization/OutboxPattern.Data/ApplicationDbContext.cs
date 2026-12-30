using Microsoft.EntityFrameworkCore;
using OutboxPattern.Domain.Entities;
using System.Reflection.Emit;
using System.Security.Principal;

namespace OutboxPattern.Data;

/// <summary>
/// Entity Framework Core database context.
/// Manages both business entities (Account) and infrastructure entities (OutboxEvent).
/// </summary>
public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Account> Accounts { get; set; } = null!;
    public DbSet<OutboxEvent> OutboxEvents { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Account configuration
        modelBuilder.Entity<Account>()
            .HasKey(a => a.Id);

        modelBuilder.Entity<Account>()
            .Property(a => a.Name)
            .IsRequired()
            .HasMaxLength(255);

        modelBuilder.Entity<Account>()
            .Property(a => a.Email)
            .IsRequired()
            .HasMaxLength(255);

        // Outbox Event configuration
        modelBuilder.Entity<OutboxEvent>()
            .HasKey(o => o.Id);

        modelBuilder.Entity<OutboxEvent>()
            .Property(o => o.AggregateType)
            .IsRequired()
            .HasMaxLength(255);

        modelBuilder.Entity<OutboxEvent>()
            .Property(o => o.AggregateId)
            .IsRequired()
            .HasMaxLength(255);

        modelBuilder.Entity<OutboxEvent>()
            .Property(o => o.EventType)
            .IsRequired()
            .HasMaxLength(255);

        modelBuilder.Entity<OutboxEvent>()
            .Property(o => o.Payload)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        // Indices for querying unpublished events
        modelBuilder.Entity<OutboxEvent>()
            .HasIndex(o => o.PublishedAt)
            .HasDatabaseName("IX_OutboxEvents_PublishedAt");

        modelBuilder.Entity<OutboxEvent>()
            .HasIndex(o => new { o.AggregateType, o.AggregateId })
            .HasDatabaseName("IX_OutboxEvents_AggregateTypeId");
    }
}
