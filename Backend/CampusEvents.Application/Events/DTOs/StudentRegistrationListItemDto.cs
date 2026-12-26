
using System.Text.Json.Serialization;
using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events.DTOs;

public sealed record StudentRegistrationListItemDto(
    Guid EventId,
    string Title,
    EventCategory Category,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string Location,
    string? CoverImageKey,
    [property: JsonConverter(typeof(JsonStringEnumConverter))]
    RegistrationStatus RegistrationStatus,
    bool IsEventCancelled,
    DateTimeOffset RegisteredAt,
    int? WaitlistPosition);
