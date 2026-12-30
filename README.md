# Event-Driven Modernization for .NET

This repository contains a working example of the transactional outbox pattern using .NET, Entity Framework Core, and xUnit.

The included sample creates an account and stores an `AccountCreated` event in the same database transaction. A publisher service then reads unpublished rows and marks successful publications as complete.

## Solution

The solution is under [`EventDrivenModernization/`](EventDrivenModernization/).

```text
EventDrivenModernization/
├── OutboxPattern.Domain/
├── OutboxPattern.Data/
├── OutboxPattern.Application/
├── OutboxPattern.Tests/
├── EventDrivenModernization.slnx
├── README.md
├── QUICK-START.md
├── OUTBOX-PATTERN.md
└── IMPLEMENTATION-SUMMARY.md
```

## Prerequisites

- .NET SDK 10.0
- An IDE that supports .NET (Visual Studio or VS Code)

## Build and Test

```bash
cd EventDrivenModernization
dotnet build EventDrivenModernization.slnx
dotnet test EventDrivenModernization.slnx
```

The test suite currently contains 17 passing tests: 12 unit tests and 5 integration tests.

## Documentation

| Document | Purpose |
|----------|---------|
| [Quick start](EventDrivenModernization/QUICK-START.md) | Build and run the sample |
| [Outbox pattern](EventDrivenModernization/OUTBOX-PATTERN.md) | Understand the pattern and its trade-offs |
| [Implementation summary](EventDrivenModernization/IMPLEMENTATION-SUMMARY.md) | Review the current code structure |

## What This Sample Demonstrates

- One `SaveChangesAsync` call persists both the account and outbox event atomically through EF Core's transaction behavior.
- `OutboxPublisher` fetches unpublished events in batches and retries them on later runs.
- A publisher marks an event only after its simulated broker publish succeeds.
- Subscribers must be idempotent because publishing can be attempted more than once.

The broker publication is simulated. This repository does not include a running ASP.NET API, RabbitMQ instance, SQL Server configuration, or Docker Compose file.

## License

MIT
