namespace CampusEvents.Application.Events.DTOs;

/// <summary>فهرست ثبت‌نام‌های قطعی و انتظار یک رویداد.</summary>
public sealed record EventParticipantsDto(
    Guid EventId,
    IReadOnlyList<EventParticipantDto> Confirmed,
    IReadOnlyList<EventParticipantDto> Waitlisted);
