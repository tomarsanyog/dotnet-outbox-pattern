namespace OutboxPattern.Domain.Entities;

/// <summary>
/// Represents an event written to the Outbox table.
/// These events are published to the message broker by a background service.
/// Critical for ensuring transactional consistency between business logic and event publishing.
/// </summary>
public class OutboxEvent
{
    public long Id { get; set; }
    public string AggregateType { get; set; } = string.Empty;
    public string AggregateId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }

    public bool IsPublished => PublishedAt.HasValue;

    public static OutboxEvent Create(
        string aggregateType,
        string aggregateId,
        string eventType,
        string payload)
    {
        return new OutboxEvent
        {
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            EventType = eventType,
            Payload = payload,
            CreatedAt = DateTime.UtcNow,
            PublishedAt = null
        };
    }

    public void MarkAsPublished()
    {
        PublishedAt = DateTime.UtcNow;
    }
}
