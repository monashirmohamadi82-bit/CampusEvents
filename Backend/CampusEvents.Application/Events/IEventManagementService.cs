using CampusEvents.Application.Events.DTOs;
using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events;

public interface IEventManagementService
{
    Task<IReadOnlyList<EventListItemDto>> GetEventsAsync(
        string? title,
        EventCategory? category,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ManagedEventDto>> GetManagedEventsAsync(
        string currentUserId,
        bool isAdmin,
        string? organizerId,
        CancellationToken cancellationToken);

    Task<EventDetailsDto?> GetEventAsync(
        Guid eventId,
        string? currentStudentId,
        CancellationToken cancellationToken);

    Task<EventDto> CreateEventAsync(
        CreateEventRequest request,
        string userId,
        CancellationToken cancellationToken);

    Task<EventDto?> UpdateEventAsync(
        Guid eventId,
        UpdateEventRequest request,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken);

    Task<bool> CancelEventAsync(
        Guid eventId,
        EventVersionRequest request,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken);

    Task<EventDto?> ChangeEventOrganizerAsync(
        Guid eventId,
        ChangeEventOrganizerRequest request,
        CancellationToken cancellationToken);

    Task<EventDto?> GetManagedEventAsync(
        Guid eventId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken);

    Task<bool> UpdateEventImageAsync(
Guid eventId,
string imageKey,
string userId,
bool isAdmin,
CancellationToken cancellationToken);
}
