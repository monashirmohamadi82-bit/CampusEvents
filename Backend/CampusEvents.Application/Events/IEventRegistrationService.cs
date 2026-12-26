using CampusEvents.Application.Events.DTOs;

namespace CampusEvents.Application.Events;

public interface IEventRegistrationService
{
    Task<EventRegistrationDto> RegisterAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken);

    Task<EventRegistrationDto?> GetRegistrationAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken);

    Task<EventParticipantsDto?> GetEventParticipantsAsync(
        Guid eventId,
        string currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken);

    Task<bool> CancelRegistrationAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken);


    Task<IReadOnlyList<StudentRegistrationListItemDto>> GetMyRegistrationsAsync(
        string userId,
        CancellationToken cancellationToken);

}
