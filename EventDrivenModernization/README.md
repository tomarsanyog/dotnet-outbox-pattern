# Event-Driven Modernization for .NET

This solution demonstrates the transactional outbox pattern with .NET 10, Entity Framework Core, and xUnit.

## Solution Layout

```text
OutboxPattern.Domain/
├── Entities/Account.cs
├── Entities/OutboxEvent.cs
└── Events/AccountCreatedEvent.cs

OutboxPattern.Data/
├── ApplicationDbContext.cs
└── Repositories/

OutboxPattern.Application/
├── Commands/
├── Handlers/CreateAccountCommandHandler.cs
└── Services/OutboxPublisher.cs

OutboxPattern.Tests/
├── Unit/
└── Integration/
```

## How It Works

1. `CreateAccountCommandHandler` creates an account.
2. It creates an `AccountCreated` payload and stores it in `OutboxEvents`.
3. `SaveChangesAsync` persists both account and event in the same database transaction.
4. `OutboxPublisher` periodically loads unpublished events in batches.
5. After a successful simulated broker publish, the publisher sets `PublishedAt`.
6. Failures leave `PublishedAt` null so a later run can retry.

This provides at-least-once delivery behavior with retryable storage. It does not provide exactly-once publishing; subscribers must deduplicate events.

## Build and Test

```bash
dotnet build EventDrivenModernization.slnx
dotnet test EventDrivenModernization.slnx
```

The current suite has 17 tests: 12 unit tests and 5 integration tests.

## Prerequisites

- .NET SDK 10.0

The tests use EF Core's in-memory provider. SQL Server packages are referenced, but no database server or Docker Compose setup is included.

## Documentation

- [QUICK-START.md](QUICK-START.md)
- [OUTBOX-PATTERN.md](OUTBOX-PATTERN.md)
- [IMPLEMENTATION-SUMMARY.md](IMPLEMENTATION-SUMMARY.md)

## Before Production

- Replace the simulated publisher with a real broker client.
- Add explicit retry/backoff and broker acknowledgement handling.
- Run the publisher from a hosted or scheduled process.
- Add monitoring and alerts for long-lived unpublished events.
- Add subscriber deduplication and event versioning.
- Add cleanup for published outbox rows.
- Consider concurrency when multiple publisher instances run.
