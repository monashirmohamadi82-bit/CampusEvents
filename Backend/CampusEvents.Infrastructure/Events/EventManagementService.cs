using System.Data;
using CampusEvents.Application.Events;
using CampusEvents.Application.Events.DTOs;
using CampusEvents.Domain.Entities;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Infrastructure.Events;

public sealed class EventManagementService(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider) : IEventManagementService
{
    private const int RowVersionLength = 8;

    public async Task<IReadOnlyList<EventListItemDto>> GetEventsAsync(
        string? title,
        EventCategory? category,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (title?.Length > 200 ||
            (category.HasValue && !Enum.IsDefined(category.Value)))
        {
            throw new EventManagementException(EventManagementFailure.InvalidRequest);
        }

        var now = timeProvider.GetUtcNow();
        var searchTerm = string.IsNullOrWhiteSpace(title)
            ? null
            : title.Trim();
        var eventQuery = dbContext.Events
            .AsNoTracking()
            .Where(eventEntity =>
                !eventEntity.IsCancelled &&
                eventEntity.StartsAt > now);
        if (searchTerm is not null)
        {
            eventQuery = eventQuery.Where(
                eventEntity => eventEntity.Title.Contains(searchTerm));
        }

        if (category.HasValue)
        {
            eventQuery = eventQuery.Where(
                eventEntity => eventEntity.Category == category.Value);
        }

        return await eventQuery
            .OrderBy(eventEntity => eventEntity.StartsAt)
            .ThenBy(eventEntity => eventEntity.Id)
            .Select(eventEntity => new EventListItemDto(
                eventEntity.Id,
                eventEntity.Title,
                eventEntity.Description,
                eventEntity.Category,
                eventEntity.StartsAt,
                eventEntity.EndsAt,
                eventEntity.Location,
                eventEntity.Capacity,
                dbContext.Registrations.Count(registration =>
                    registration.EventId == eventEntity.Id &&
                    registration.Status == RegistrationStatus.Confirmed),
                eventEntity.CoverImageKey))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ManagedEventDto>> GetManagedEventsAsync(
        string currentUserId,
        bool isAdmin,
        string? organizerId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new EventManagementException(EventManagementFailure.InvalidRequest);
        }

        var requestedOrganizerId = NormalizeOptional(organizerId);
        if (!isAdmin &&
            requestedOrganizerId is not null &&
            requestedOrganizerId != currentUserId)
        {
            throw new EventManagementException(EventManagementFailure.Forbidden);
        }

        var ownerId = isAdmin
            ? requestedOrganizerId
            : currentUserId;
        return await dbContext.Events
            .AsNoTracking()
            .Where(eventEntity =>
                ownerId == null || eventEntity.OrganizerId == ownerId)
            .OrderBy(eventEntity => eventEntity.StartsAt)
            .ThenBy(eventEntity => eventEntity.Id)
            .Select(eventEntity => new ManagedEventDto(
                eventEntity.Id,
                eventEntity.Title,
                eventEntity.Category,
                eventEntity.StartsAt,
                eventEntity.EndsAt,
                eventEntity.Location,
                eventEntity.Capacity,
                dbContext.Registrations.Count(registration =>
                    registration.EventId == eventEntity.Id &&
                    registration.Status == RegistrationStatus.Confirmed),
                dbContext.Registrations.Count(registration =>
                    registration.EventId == eventEntity.Id &&
registration.Status == RegistrationStatus.Waitlisted),
eventEntity.IsCancelled,
eventEntity.CoverImageKey))
            .ToListAsync(cancellationToken);
    }

    public async Task<EventDetailsDto?> GetEventAsync(
        Guid eventId,
        string? currentStudentId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (eventId == Guid.Empty)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        var eventData = await dbContext.Events
            .AsNoTracking()
            .Where(candidate =>
                candidate.Id == eventId &&
                !candidate.IsCancelled &&
                candidate.StartsAt > now)
            .Select(eventEntity => new
            {
                eventEntity.Id,
                eventEntity.Title,
                eventEntity.Description,
                eventEntity.Category,
                eventEntity.StartsAt,
                eventEntity.EndsAt,
                eventEntity.Location,
                eventEntity.Capacity,
                ConfirmedRegistrationCount = dbContext.Registrations.Count(
                    registration => registration.EventId == eventEntity.Id &&
                                    registration.Status == RegistrationStatus.Confirmed),
                eventEntity.CoverImageKey
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (eventData is null)
        {
            return null;
        }

        StudentEventRegistrationDto? currentUserRegistration = null;
        if (!string.IsNullOrWhiteSpace(currentStudentId))
        {
            var registration = await dbContext.Registrations
                .AsNoTracking()
                .Where(candidate =>
                    candidate.EventId == eventId &&
                    candidate.UserId == currentStudentId)
                .Select(candidate => new
                {
                    candidate.Id,
                    candidate.Status,
                    candidate.WaitlistEnteredAt
                })
                .SingleOrDefaultAsync(cancellationToken);

            if (registration is null ||
                registration.Status == RegistrationStatus.Cancelled)
            {
                currentUserRegistration = new(
                    Status: StudentEventRegistrationStatus.NotRegistered,
                    WaitlistPosition: null);
            }
            else if (registration.Status == RegistrationStatus.Waitlisted)
            {
                var waitlistedBefore = await dbContext.Registrations
                    .CountAsync(candidate =>
                        candidate.EventId == eventId &&
                        candidate.Status == RegistrationStatus.Waitlisted &&
                        (candidate.WaitlistEnteredAt < registration.WaitlistEnteredAt ||
                         (candidate.WaitlistEnteredAt == registration.WaitlistEnteredAt &&
                          candidate.Id.CompareTo(registration.Id) < 0)),
                        cancellationToken);
                currentUserRegistration = new(
                    Status: StudentEventRegistrationStatus.Waitlisted,
                    WaitlistPosition: waitlistedBefore + 1);
            }
            else
            {
                currentUserRegistration = new(
                    Status: StudentEventRegistrationStatus.Confirmed,
                    WaitlistPosition: null);
            }
        }

        return new EventDetailsDto(
            eventData.Id,
            eventData.Title,
            eventData.Description,
            eventData.Category,
            eventData.StartsAt,
            eventData.EndsAt,
            eventData.Location,
            eventData.Capacity,
            eventData.ConfirmedRegistrationCount,
            eventData.Capacity - eventData.ConfirmedRegistrationCount,
            eventData.CoverImageKey,
            currentUserRegistration);
    }

    public async Task<EventDto?> GetManagedEventAsync(
        Guid eventId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var eventEntity = await dbContext.Events
            .SingleOrDefaultAsync(
                item => item.Id == eventId,
                cancellationToken);

        if (eventEntity is null)
        {
            return null;
        }

        if (!isAdmin && eventEntity.OrganizerId != userId)
        {
            throw new EventManagementException(
                EventManagementFailure.Forbidden);
        }

        return ToDto(eventEntity);
    }

    public async Task<EventDto> CreateEventAsync(
        CreateEventRequest request,
        string userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateEvent(request.Title, request.Description, request.Category,
            request.StartsAt, request.EndsAt, request.Location, request.Capacity,
            request.CoverImageKey);
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new EventManagementException(EventManagementFailure.InvalidRequest);
        }

        var now = timeProvider.GetUtcNow();
        var eventEntity = new Event
        {
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Category = request.Category,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            Location = request.Location.Trim(),
            Capacity = request.Capacity,
            CreatedByUserId = userId,
            OrganizerId = userId,
            CoverImageKey = NormalizeOptional(request.CoverImageKey),
            CreatedAt = now,
            UpdatedAt = now
        };

        dbContext.Events.Add(eventEntity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(eventEntity);
    }

    public async Task<EventDto?> UpdateEventAsync(
        Guid eventId,
        UpdateEventRequest request,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateEvent(request.Title, request.Description, request.Category,
            request.StartsAt, request.EndsAt, request.Location, request.Capacity,
            request.CoverImageKey);
        var expectedVersion = ParseRowVersion(request.RowVersion);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var eventEntity = await LoadLockedEventAsync(eventId, cancellationToken);
        if (eventEntity is null)
        {
            return null;
        }

        if (!isAdmin && eventEntity.OrganizerId != userId)
        {
            throw new EventManagementException(EventManagementFailure.Forbidden);
        }

        EnsureEditable(eventEntity);
        EnsureVersionMatches(eventEntity, expectedVersion);

        var confirmedCount = await dbContext.Registrations.CountAsync(
            registration => registration.EventId == eventId &&
                            registration.Status == RegistrationStatus.Confirmed,
            cancellationToken);
        if (request.Capacity < confirmedCount)
        {
            throw new EventManagementException(
                EventManagementFailure.CapacityBelowConfirmedRegistrations);
        }

        ApplyChanges(eventEntity, request);
        eventEntity.UpdatedAt = timeProvider.GetUtcNow();
        await SaveWithConcurrencyHandlingAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(eventEntity);
    }

    public async Task<bool> CancelEventAsync(
        Guid eventId,
        EventVersionRequest request,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var expectedVersion = ParseRowVersion(request.RowVersion);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var eventEntity = await LoadLockedEventAsync(eventId, cancellationToken);
        if (eventEntity is null)
        {
            return false;
        }

        if (!isAdmin && eventEntity.OrganizerId != userId)
        {
            throw new EventManagementException(EventManagementFailure.Forbidden);
        }

        EnsureVersionMatches(eventEntity, expectedVersion);
        if (!eventEntity.IsCancelled)
        {
            eventEntity.IsCancelled = true;
            eventEntity.UpdatedAt = timeProvider.GetUtcNow();
            await SaveWithConcurrencyHandlingAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<EventDto?> ChangeEventOrganizerAsync(
        Guid eventId,
        ChangeEventOrganizerRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(request.OrganizerId))
        {
            throw new EventManagementException(EventManagementFailure.InvalidRequest);
        }

        var expectedVersion = ParseRowVersion(request.RowVersion);
        var newOrganizerId = request.OrganizerId.Trim();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var eventEntity = await LoadLockedEventAsync(eventId, cancellationToken);
        if (eventEntity is null)
        {
            return null;
        }

        EnsureEditable(eventEntity);
        EnsureVersionMatches(eventEntity, expectedVersion);
        var isOrganizer = await dbContext.Users.AnyAsync(
            user => user.Id == newOrganizerId &&
                    user.Role == UserRole.Organizer &&
                    user.AccountStatus == AccountStatus.Active,
            cancellationToken);
        if (!isOrganizer)
        {
            throw new EventManagementException(EventManagementFailure.InvalidOrganizer);
        }

        eventEntity.OrganizerId = newOrganizerId;
        eventEntity.UpdatedAt = timeProvider.GetUtcNow();
        await SaveWithConcurrencyHandlingAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(eventEntity);
    }

    public async Task<bool> UpdateEventImageAsync(
        Guid eventId,
        string imageKey,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(imageKey) ||
            imageKey.Length > 512 ||
            string.IsNullOrWhiteSpace(userId))
        {
            throw new EventManagementException(
                EventManagementFailure.InvalidRequest);
        }

        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var eventEntity = await LoadLockedEventAsync(
            eventId,
            cancellationToken);

        if (eventEntity is null)
            return false;

        if (!isAdmin && eventEntity.OrganizerId != userId)
        {
            throw new EventManagementException(
                EventManagementFailure.Forbidden);
        }

        EnsureEditable(eventEntity);

        eventEntity.CoverImageKey = imageKey.Trim();
        eventEntity.UpdatedAt = timeProvider.GetUtcNow();

        await SaveWithConcurrencyHandlingAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private async Task<Event?> LoadLockedEventAsync(
        Guid eventId,
        CancellationToken cancellationToken) =>
        await dbContext.Events
            .FromSqlInterpolated(
                $"SELECT * FROM [Events] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {eventId}")
            .SingleOrDefaultAsync(cancellationToken);

    private async Task SaveWithConcurrencyHandlingAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new EventManagementException(
                EventManagementFailure.ConcurrencyConflict);
        }
    }

    private void EnsureVersionMatches(Event eventEntity, byte[] expectedVersion)
    {
        var currentVersion = dbContext.Entry(eventEntity)
            .Property<byte[]>("RowVersion")
            .CurrentValue;
        if (currentVersion is null ||
            !currentVersion.AsSpan().SequenceEqual(expectedVersion))
        {
            throw new EventManagementException(
                EventManagementFailure.ConcurrencyConflict);
        }
    }

    private static byte[] ParseRowVersion(string rowVersion)
    {
        if (string.IsNullOrWhiteSpace(rowVersion))
        {
            throw new EventManagementException(EventManagementFailure.InvalidRequest);
        }

        try
        {
            var value = Convert.FromBase64String(rowVersion);
            return value.Length == RowVersionLength
                ? value
                : throw new EventManagementException(
                    EventManagementFailure.InvalidRequest);
        }
        catch (FormatException)
        {
            throw new EventManagementException(EventManagementFailure.InvalidRequest);
        }
    }

    private static void ValidateEvent(
        string title,
        string description,
        EventCategory category,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string location,
        int capacity,
        string? coverImageKey)
    {
        if (string.IsNullOrWhiteSpace(title) ||
            title.Length > 200 ||
            string.IsNullOrWhiteSpace(description) ||
            description.Length > 4000 ||
            string.IsNullOrWhiteSpace(location) ||
            location.Length > 300 ||
            capacity <= 0 ||
            startsAt >= endsAt ||
            !Enum.IsDefined(category) ||
            coverImageKey?.Length > 512)
        {
            throw new EventManagementException(EventManagementFailure.InvalidRequest);
        }
    }

    private static void EnsureEditable(Event eventEntity)
    {
        if (eventEntity.IsCancelled)
        {
            throw new EventManagementException(EventManagementFailure.EventCancelled);
        }
    }

    private static void ApplyChanges(Event eventEntity, UpdateEventRequest request)
    {
        eventEntity.Title = request.Title.Trim();
        eventEntity.Description = request.Description.Trim();
        eventEntity.Category = request.Category;
        eventEntity.StartsAt = request.StartsAt;
        eventEntity.EndsAt = request.EndsAt;
        eventEntity.Location = request.Location.Trim();
        eventEntity.Capacity = request.Capacity;
        eventEntity.CoverImageKey = NormalizeOptional(request.CoverImageKey);
    }

    private EventDto ToDto(Event eventEntity)
    {
        var rowVersion = dbContext.Entry(eventEntity)
            .Property<byte[]>("RowVersion")
            .CurrentValue;
        if (rowVersion is null)
        {
            throw new InvalidOperationException("The event row version was not loaded.");
        }

        return new EventDto(
            eventEntity.Id,
            eventEntity.Title,
            eventEntity.Description,
            eventEntity.Category,
            eventEntity.StartsAt,
            eventEntity.EndsAt,
            eventEntity.Location,
            eventEntity.Capacity,
            eventEntity.CreatedByUserId,
            eventEntity.OrganizerId,
            eventEntity.IsCancelled,
            eventEntity.CoverImageKey,
            eventEntity.CreatedAt,
            eventEntity.UpdatedAt,
            Convert.ToBase64String(rowVersion));
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
