using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>وضعیت ثبت‌نام کاربر در یک رویداد.</summary>
public sealed record EventRegistrationDto(
    Guid Id,
    Guid EventId,
    RegistrationStatus Status,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? WaitlistEnteredAt);
