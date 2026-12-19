using System.Text.Json.Serialization;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>وضعیت ثبت‌نام دانشجوی جاری در جزئیات رویداد.</summary>
public sealed record StudentEventRegistrationDto(
    [property: JsonConverter(typeof(JsonStringEnumConverter))]
    StudentEventRegistrationStatus Status,
    int? WaitlistPosition);
