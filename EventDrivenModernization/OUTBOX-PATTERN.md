# The Outbox Pattern: Why It Matters and How I Got Here

## The Story

Three years ago, I was supporting a system that randomly lost orders. Not all orders - just sometimes. A customer would place an order, we'd charge their card, but inventory wouldn't decrement. They'd think they didn't have stock when they did.

We'd spend hours chasing ghosts. Logs looked fine. Database looked fine. But the inventory service never got the message.

Here's what was happening:

```
1. Order API creates order in database ✓
2. Order API publishes "OrderCreated" event to RabbitMQ
3. Network blip. Event gets lost. ✗
4. Inventory service never gets notified
5. Stock doesn't update
6. We look incompetent
```

The problem? The database write and the message publish were separate operations. If publishing failed, we'd already committed the order to the database.

**This is the problem the Outbox Pattern solves.**

## The Pattern (Simple Version)

Instead of:
```
Save order → Publish event (two separate things)
```

Do this:
```
Save order AND save event to same database → Publish from database (one transaction + background process)
```

If anything fails? The entire transaction rolls back. Both succeed or both fail. No inconsistency.

## How It Actually Works

Let me walk through real code from this repo:

### Step 1: Receive Request

```csharp
public async Task<Guid> HandleAsync(CreateAccountCommand command)
{
    // User requests: "Create account for john@example.com"
```

### Step 2: Start Transaction

```csharp
    // Begin a database transaction
    // Everything after this either all succeeds or all fails
```

### Step 3: Create Business Entity

```csharp
    // Create the account
    var account = Account.Create(command.Name, command.Email);
    await accountRepository.AddAsync(account);
    // At this point: Account is in memory, NOT in database yet
```

### Step 4: Create the Event

```csharp
    // Create a domain event describing what happened
    var domainEvent = new AccountCreatedEvent
    {
        AccountId = account.Id,
        Name = account.Name,
        Email = account.Email,
        CreatedAt = account.CreatedAt
    };
```

### Step 5: Store Event in Outbox

```csharp
    // Here's the magic: Store the event in a database table (Outbox)
    var outboxEvent = OutboxEvent.Create(
        aggregateType: "Account",
        aggregateId: account.Id.ToString(),
        eventType: "AccountCreated",
        payload: JsonConvert.SerializeObject(domainEvent)
    );
    
    await outboxRepository.AddAsync(outboxEvent);
    // At this point: Account and Event are in memory, NOT in database yet
```

### Step 6: Commit Everything

```csharp
    // Save BOTH account and event; EF Core wraps this SaveChanges call in a database transaction
    await dbContext.SaveChangesAsync();
    
    // If this succeeds: Both account and event are safely in database
    // If this fails: Neither one is saved. Perfect consistency.
```

**That's it. That's the entire pattern.**

## The Database Schema

The pattern needs two tables:

```sql
-- Your business table
CREATE TABLE Accounts (
    Id UNIQUEIDENTIFIER PRIMARY KEY,
    Name NVARCHAR(255) NOT NULL,
    Email NVARCHAR(255) NOT NULL UNIQUE,
    CreatedAt DATETIME2 NOT NULL
);

-- The Outbox table (store events here)
CREATE TABLE OutboxEvents (
    Id BIGINT PRIMARY KEY IDENTITY(1,1),
    AggregateType NVARCHAR(255) NOT NULL,      -- "Account"
    AggregateId NVARCHAR(255) NOT NULL,        -- account ID
    EventType NVARCHAR(255) NOT NULL,          -- "AccountCreated"
    Payload NVARCHAR(MAX) NOT NULL,            -- JSON: {AccountId, Name, Email, ...}
    CreatedAt DATETIME2 NOT NULL,
    PublishedAt DATETIME2 NULL,                 -- NULL = not published yet
    
    -- Indices for fast queries
    INDEX IX_OutboxEvents_PublishedAt (PublishedAt),
    INDEX IX_OutboxEvents_AggregateTypeId (AggregateType, AggregateId)
);
```

The key insight: **Both tables. One transaction. All or nothing.**

## The Background Publisher

Now, the events are safely in the Outbox table. But they need to reach subscribers (email service, inventory service, etc.).

That's the background publisher:

```csharp
public async Task PublishPendingEventsAsync()
{
    // 1. Poll the Outbox table for unpublished events
    var unpublishedEvents = await outboxRepository.GetUnpublishedAsync(batchSize: 100);
    
    if (!unpublishedEvents.Any())
        return;  // Nothing to do
    
    // 2. For each event, publish to the message broker
    foreach (var outboxEvent in unpublishedEvents)
    {
        try
        {
            // Send to RabbitMQ, Kafka, Azure Service Bus, etc.
            await PublishEventToBrokerAsync(outboxEvent);
            
            // 3. Mark as published (so we don't send twice)
            outboxEvent.MarkAsPublished();
            await outboxRepository.UpdateAsync(outboxEvent);
        }
        catch (Exception ex)
        {
            // If publishing fails: DON'T mark as published
            // On next run, we'll try again
            logger.Error(ex, "Failed to publish event");
        }
    }
}
```

**What makes this reliable:**

- If the publisher crashes mid-publish? No problem. Event is still in Outbox.
- If the message broker is down? No problem. We retry on the next run.
- If we publish the same event twice? That's ok - subscribers should be idempotent.

## Why This Beats the Alternatives

### Alternative 1: Publish First, Then Save

```csharp
// WRONG
await publishEventToBroker(event);  // ✓ Message sent
await saveOrderToDatabase(order);   // ✗ Database fails!
// Result: Message was sent but order wasn't saved
```

### Alternative 2: Save First, Then Publish

```csharp
// WRONG
await saveOrderToDatabase(order);   // ✓ Order saved
await publishEventToBroker(event);  // ✗ Broker fails!
// Result: Order exists but event was never sent
```

### Outbox Pattern

```csharp
// CORRECT
using (var transaction = db.BeginTransaction())
{
    await saveOrderToDatabase(order);              // ✓
    await saveEventToOutbox(event);                // ✓
    await transaction.CommitAsync();               // ✓ Both or nothing
}
// Later...
await publishEventFromOutbox();                    // ✓ Retry-safe
```

## Real-World Scenario

Let me walk through what happens when things go wrong:

### Scenario 1: Broker is Down

```
Time 1:
  - Order API: Save order + save event to Outbox ✓
  - Publisher: Try to publish to broker ✗ (broker down)
  - Publisher: DON'T mark event as published
  
Time 2 (5 minutes later):
  - Broker comes back online
  - Publisher: Try again
  - Publisher: Successfully publish ✓
  - Publisher: Mark as published
```

Result: Event is eventually delivered. No lost events.

### Scenario 2: Publisher Crashes

```
Time 1:
  - Order API: Save order + save event to Outbox ✓
  - Publisher: Publishing event #1... crash!
  - Publisher process dies
  
Time 2 (publisher restarts):
  - Database still has events marked as unpublished
  - Publisher: Looks for unpublished events
  - Publisher: Finds event #1 again
  - Publisher: Publishes it successfully ✓
```

Result: No events lost.

### Scenario 3: Duplicate Publish

```
Time 1:
  - Publisher publishes event "OrderCreated" ✓
  - Publisher tries to update "PublishedAt" timestamp
  - Network glitch - update doesn't go through
  
Time 2:
  - Publisher doesn't see "PublishedAt" set
  - Publisher publishes same event AGAIN
  - Inventory service gets "OrderCreated" twice
  
  ...but inventory service is idempotent
  ...so processing it twice = same as processing once ✓
```

Result: Subscribers need idempotency, but that's their responsibility.

## Implementation Details I Learned the Hard Way

### 1. The Outbox Table Grows

Every event is a row. After a year, you might have millions of rows.

**Solution:** Clean up published events

```csharp
public async Task CleanupOldPublishedEventsAsync(int daysToKeep = 30)
{
    var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);
    
    // Delete events older than 30 days AND already published
    var deletedCount = await context.OutboxEvents
        .Where(o => o.PublishedAt.HasValue && o.PublishedAt < cutoffDate)
        .ToListAsync();
    
    context.OutboxEvents.RemoveRange(deletedCount);
    await context.SaveChangesAsync();
}
```

Run this daily. Keep 30 days of history (or whatever your compliance requires).

### 2. Indexing Matters

If you don't index the Outbox table properly, polling becomes slow.

**What I do:**

```sql
-- Index 1: Find unpublished events quickly
CREATE INDEX IX_OutboxEvents_PublishedAt 
ON OutboxEvents(PublishedAt, CreatedAt);

-- Index 2: Find events by aggregate (useful for debugging)
CREATE INDEX IX_OutboxEvents_AggregateTypeId 
ON OutboxEvents(AggregateType, AggregateId);
```

Without these, polling 10 million rows becomes a performance nightmare.

### 3. Batch Size is a Sweet Spot

Publishing ALL events at once can crash your system.

**What I do:**

```csharp
const int BatchSize = 100;  // Process 100 events per run
var unpublished = await repo.GetUnpublishedAsync(BatchSize);
```

100 is a good starting point. Test under load in your environment.

### 4. Subscriber Idempotency

Your subscribers MUST handle getting the same event twice.

**Example:**

```csharp
// WRONG - Processes same OrderCreated twice
await ProcessOrder(order);
await IncrementInventory(order.ProductId);

// RIGHT - Checks if already processed
var alreadyProcessed = await db.ProcessedEvents
    .Any(p => p.EventId == order.Id);

if (!alreadyProcessed)
{
    await ProcessOrder(order);
    await IncrementInventory(order.ProductId);
    await db.SaveProcessedEvent(order.Id);
}
```

It sucks, but it's necessary.

## When This Pattern Saves You

 **E-commerce systems** - Orders must reliably trigger payments, fulfillment, notifications

 **Financial systems** - Money transfers must trigger audit logs, regulatory reporting

 **SaaS platforms** - User signups must trigger account provisioning, emails, analytics

 **Multi-service systems** - When one service needs to notify others reliably

## When You DON'T Need This

 Simple CRUD APIs with no events

 Read-only systems

 When losing a notification is acceptable

 Single-process, synchronous systems

## The Trade-Offs

**What you gain:**
- At-least-once event delivery when the publisher remains operational
- Consistency (no orphaned events)
- Eventual consistency is now predictable

**What you pay:**
- More database traffic (polling the Outbox)
- Complexity (need a background publisher)
- Event storage grows (needs cleanup)
- Need idempotency logic in subscribers
- More things to monitor and debug

**Is it worth it?** If you need reliability, yes. If you don't, it's over-engineering.

## Testing This Pattern

I included 17 tests because distributed systems are hard to test.

**Unit tests:**
- Test the handler in isolation (creates account + event)
- Test the publisher logic (marks as published)
- Test repository operations (save, query)

**Integration tests:**
- Test full flow: create account, publish, clean up
- Test transaction rollback (if account creation fails, event shouldn't exist)
- Test batch processing (publisher processes in batches)

Run them:

```bash
dotnet test
```

All 17 should pass. If one fails, the pattern broke somewhere.

## From Real Production

Things that actually happened to me:

1. **Forgot to index the Outbox table** → Polling became slow → System melted down on Friday
2. **Set batch size to 1000** → Killed the message broker with traffic spikes
3. **Didn't clean up old events** → Table grew to 500M rows → Queries became slow
4. **Subscriber wasn't idempotent** → Same order processed twice → Double-charged customers
5. **Used different transactions** → "Oh wait, we ARE losing events, it's just rare"

This pattern solves most of these. But you still need monitoring and care.

## How to Implement This in Your System

**Step 1:** Create an Outbox table (use the SQL above)

**Step 2:** In your command handler, add event to Outbox

**Step 3:** Commit both account + event in one transaction

**Step 4:** Create a background service that polls and publishes

**Step 5:** Monitor it. Set up alerts for:
- Outbox table growing too fast
- Publisher failing repeatedly
- Events stuck in Outbox for too long

**Step 6:** Plan your cleanup strategy

## Questions People Ask Me

**Q: What if my database doesn't support transactions?**
A: You need a database that supports transactions. Period.

**Q: Can I use MongoDB?**
A: MongoDB supports transactions since 4.0. Same pattern works.

**Q: What about cloud event stores?**
A: Good question. Azure Event Grid, AWS EventBridge - they have different models. But the same principle applies: atomic writes.

**Q: How do I handle schema changes to events?**
A: Store the event version and schema. Use a serialization format that handles versioning.

**Q: What if the publisher crashes during publish?**
A: The event stays in Outbox. When publisher restarts, it tries again.

## The Bottom Line

**The Outbox Pattern provides:**
- Atomic storage of the business change and its event within a supported transaction
- Retryable event delivery after broker or publisher failures
- At-least-once delivery semantics that allow subscribers to receive the same event more than once

**You have to provide:**
- Idempotent subscriber logic
- Proper database indexing
- Event cleanup strategy
- Monitoring and alerting

This is a focused implementation and learning reference. Production use still requires a real broker, hosted publisher, retry policy, monitoring, and subscriber idempotency.

---

**Have questions? Look at the code in this repo. It's the production version of everything explained here.**


