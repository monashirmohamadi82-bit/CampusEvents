using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>اطلاعات عمومی رویداد آینده به‌همراه وضعیت ظرفیت.</summary>
public sealed record EventListItemDto(
    Guid Id,
    string Title,
    string Description,
    EventCategory Category,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string Location,
    int Capacity,
    int ConfirmedRegistrationCount,
    string? CoverImageKey)
{
    /// <summary>ظرفیت باقی‌مانده پس از کسر ثبت‌نام‌های قطعی.</summary>
    public int RemainingCapacity => Capacity - ConfirmedRegistrationCount;
}
