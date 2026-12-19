using System.Text.Json.Serialization;
using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>جزئیات عمومی رویداد به‌همراه آمار ظرفیت و وضعیت دانشجوی درخواست‌دهنده.</summary>
public sealed record EventDetailsDto(
    Guid Id,
    string Title,
    string Description,
    EventCategory Category,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string Location,
    int Capacity,
    int ConfirmedRegistrationCount,
    int RemainingCapacity,
    string? CoverImageKey,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    StudentEventRegistrationDto? CurrentUserRegistration);
