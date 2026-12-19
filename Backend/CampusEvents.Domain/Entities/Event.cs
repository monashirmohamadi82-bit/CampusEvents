using CampusEvents.Domain.Enums;

namespace CampusEvents.Domain.Entities;

public sealed class Event
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Title { get; set; }

    public required string Description { get; set; }

    public EventCategory Category { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset EndsAt { get; set; }

    public required string Location { get; set; }

    public int Capacity { get; set; }

    public required string CreatedByUserId { get; set; }

    public required string OrganizerId { get; set; }

    public bool IsCancelled { get; set; }

    public string? CoverImageKey { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
