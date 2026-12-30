


# Quick Start: Get This Running in 5 Minutes

I've been there - excited to explore code but frustrated with long setup instructions. This is designed to get you running fast.

## What You'll Have in 5 Minutes

 The entire solution builds
 All 17 tests pass
 Working code you can explore
 A clear picture of what's happening

## The Super Fast Way (Windows)

### 1. Prerequisites Check

```bash
# Check if .NET 10 is installed
dotnet --version
```

If `dotnet --version` does not report a .NET 10 SDK, download it from the [.NET 10 download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

### 2. Build (1 minute)

```powershell
cd D:\Github\dotnet-outbox-pattern\EventDrivenModernization
dotnet build EventDrivenModernization.slnx
```

You'll see:
```
Build succeeded.
```

If it doesn't, you're missing .NET 10. Go back to step 1.

### 3. Run Tests (2 minutes)

```powershell
dotnet test EventDrivenModernization.slnx
```

You should see output similar to:
```
Passed!  - Failed: 0, Passed: 17, Skipped: 0, Total: 17
```

**That's it.** All 17 tests should pass.

## What Just Happened

You just ran:
- 12 unit tests using EF Core's in-memory provider
- 5 integration tests covering the workflow
- Covering success cases, failures, edge cases

## Open in Visual Studio

Want to explore the code?

```powershell
# From the project folder:
start EventDrivenModernization.slnx
```

This opens Visual Studio with everything configured.

## Open in VS Code

VS Code users:

```bash
code .
```

You'll need:
- C# Dev Kit extension
- .NET SDK (already checked above)

## Explore the Code

**Where to start:**

1. Open `OutboxPattern.Application/Handlers/CreateAccountCommandHandler.cs`
   - This is the core: account creation + event storage in one transaction
   - Read the comments - they explain the pattern

2. Look at `OutboxPattern.Application/Services/OutboxPublisher.cs`
   - This is the background service: publishes from the Outbox table

3. Check the tests: `OutboxPattern.Tests/`
   - Shows exactly how to use the pattern
   - Each test is a scenario you'll face

## Actually Want to Change Something?

Go ahead! That's how you learn.

**Try this:**

```bash
# Make a change to the code
# Then run:
dotnet build
dotnet test

# If tests fail, look at the error message
# It tells you exactly what broke
```

## Infrastructure

This repository does not include Docker Compose, a RabbitMQ container, or a SQL Server connection configuration. The tests use EF Core's in-memory provider, and broker publishing is simulated.

## Common First Questions

**Q: I got an error about .NET SDK?**
A: You need .NET 10. Download from: https://dotnet.microsoft.com/download/dotnet/10.0

**Q: Tests are slow?**
A: Test duration varies by machine and can take around 15 seconds or more.

**Q: Can I modify and run again?**
A: Yes! Change code, run `dotnet test` again. Try breaking it on purpose - that teaches you fast.

**Q: How do I clear the build?**
A: `dotnet clean` then `dotnet build`

**Q: I'm on Mac/Linux?**
A: Same commands! Just adjust paths from backslashes to forward slashes.

## Next: Understand What You're Looking At

The code has three layers:

```
Application Layer
└─ CreateAccountCommandHandler
   └─ "Create account AND write event in same transaction"
   
Data Layer  
└─ Repositories
   └─ "Save to database"

Domain Layer
└─ Account, OutboxEvent, Events
   └─ "What are we saving?"
```

## Then: Read the Pattern Explanation

Once tests are passing, read this:

[OUTBOX-PATTERN.md](OUTBOX-PATTERN.md)

It explains:
- Why this pattern exists (problem it solves)
- How it works (step by step)
- When to use it (and when NOT to)
- Real-world trade-offs

## After That: Adapt for Your System

The pattern works for:
- Creating orders
- Publishing notifications
- Syncing data between services
- Any scenario where you need reliable events

Just copy the approach and change the domain objects.

## Stuck?

1. **Check the error message** - It usually tells you what's wrong
2. **Look at the test code** - It shows how things should work
3. **Read the code comments** - They explain the why
4. **Review the production checklist in README.md**

## You're Ready

You've got working code, tests proving it works, and documentation explaining it.

From here:
- Explore the code
- Modify it
- Break it and fix it
- Then adapt it for your needs

That's how you actually learn.

---

**Happy building!** 


