namespace CampusEvents.Application.Events.DTOs;

/// <summary>اطلاعات ضروری دانشجو در فهرست شرکت‌کنندگان رویداد.</summary>
public sealed record EventParticipantDto(
    string FirstName,
    string LastName,
    string? StudentNumber);
