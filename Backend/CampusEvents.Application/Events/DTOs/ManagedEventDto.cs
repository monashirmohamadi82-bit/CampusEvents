using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>اطلاعات مدیریتی رویداد بدون نمایش اطلاعات ثبت‌نام‌کنندگان.</summary>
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
    bool IsCancelled);
