using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events.DTOs;

public sealed record ManagedEventDto(
    Guid Id,
    string Title,
    EventCategory Category,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string Location,
    int Capacity,
    int ConfirmedRegistrationCount,
    int WaitlistedRegistrationCount,
    bool IsCancelled,
    string? CoverImageKey);