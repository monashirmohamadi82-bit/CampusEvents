using CampusEvents.Domain.Enums;

namespace CampusEvents.Domain.Entities;

public sealed class Registration
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid EventId { get; set; }

    public required string StudentId { get; set; }

    public RegistrationStatus Status { get; set; }

    public DateTimeOffset RegisteredAt { get; set; }

    public DateTimeOffset? WaitlistEnteredAt { get; set; }
}
