using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>اطلاعات رویداد، وضعیت مالکیت و نسخهٔ هم‌زمانی.</summary>
public sealed record EventDto(
    Guid Id,
    string Title,
    string Description,
    EventCategory Category,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string Location,
    int Capacity,
    string CreatedByUserId,
    string OrganizerId,
    bool IsCancelled,
    string? CoverImageKey,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string RowVersion);
