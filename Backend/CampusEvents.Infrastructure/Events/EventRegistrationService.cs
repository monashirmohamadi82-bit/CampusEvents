using System.Data;
using CampusEvents.Application.Events;
using CampusEvents.Application.Events.DTOs;
using CampusEvents.Domain.Entities;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Infrastructure.Events;

public sealed class EventRegistrationService(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider) : IEventRegistrationService
{
    public async Task<EventRegistrationDto> RegisterAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateRequest(eventId, userId);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var eventEntity = await LoadLockedEventAsync(eventId, cancellationToken);
        if (eventEntity is null)
        {
            throw new EventRegistrationException(EventRegistrationFailure.EventNotFound);
        }

        await EnsureStudentAsync(userId, cancellationToken);
        EnsureRegistrationAllowed(eventEntity);

        var registration = await dbContext.Registrations.SingleOrDefaultAsync(
            candidate => candidate.EventId == eventId && candidate.UserId == userId,
            cancellationToken);
        if (registration is not null &&
            registration.Status != RegistrationStatus.Cancelled)
        {
            throw new EventRegistrationException(
                EventRegistrationFailure.AlreadyRegistered);
        }

        var now = timeProvider.GetUtcNow();
        var confirmedCount = await dbContext.Registrations.CountAsync(
            candidate => candidate.EventId == eventId &&
                         candidate.Status == RegistrationStatus.Confirmed,
            cancellationToken);
        var status = confirmedCount < eventEntity.Capacity
            ? RegistrationStatus.Confirmed
            : RegistrationStatus.Waitlisted;

        if (registration is null)
        {
            registration = new Registration
            {
                EventId = eventId,
                UserId = userId,
                Status = status,
                RegisteredAt = now,
                WaitlistEnteredAt = status == RegistrationStatus.Waitlisted
                    ? now
                    : null
            };
            dbContext.Registrations.Add(registration);
        }
        else
        {
            registration.Status = status;
            registration.RegisteredAt = now;
            registration.WaitlistEnteredAt = status == RegistrationStatus.Waitlisted
                ? now
                : null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(registration);
    }

    public async Task<EventRegistrationDto?> GetRegistrationAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateRequest(eventId, userId);

        var registration = await dbContext.Registrations
            .AsNoTracking()
            .SingleOrDefaultAsync(
                candidate => candidate.EventId == eventId &&
                             candidate.UserId == userId,
                cancellationToken);
        return registration is null ? null : ToDto(registration);
    }


    public async Task<IReadOnlyList<StudentRegistrationListItemDto>> GetMyRegistrationsAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new EventRegistrationException(
                EventRegistrationFailure.InvalidRequest);
        }

        await EnsureStudentAsync(userId, cancellationToken);

        var registrations = await (
            from registration in dbContext.Registrations.AsNoTracking()
            join eventEntity in dbContext.Events.AsNoTracking()
                on registration.EventId equals eventEntity.Id
            where registration.UserId == userId
            orderby eventEntity.StartsAt descending
            select new
            {
                registration.Id,
                registration.EventId,
                registration.Status,
                registration.RegisteredAt,
                eventEntity.Title,
                eventEntity.Category,
                eventEntity.StartsAt,
                eventEntity.EndsAt,
                eventEntity.Location,
                eventEntity.CoverImageKey,
                eventEntity.IsCancelled
            })
            .ToListAsync(cancellationToken);

        var eventIds = registrations
            .Select(registration => registration.EventId)
            .Distinct()
            .ToArray();

        var waitlistedRegistrations = await dbContext.Registrations
            .AsNoTracking()
            .Where(registration =>
                eventIds.Contains(registration.EventId) &&
                registration.Status == RegistrationStatus.Waitlisted)
            .OrderBy(registration => registration.EventId)
            .ThenBy(registration => registration.WaitlistEnteredAt)
            .ThenBy(registration => registration.Id)
            .Select(registration => new
            {
                registration.Id,
                registration.EventId
            })
            .ToListAsync(cancellationToken);

        var waitlistPositions = waitlistedRegistrations
            .GroupBy(registration => registration.EventId)
            .SelectMany(group => group.Select(
                (registration, index) => new
                {
                    registration.Id,
                    Position = index + 1
                }))
            .ToDictionary(
                registration => registration.Id,
                registration => registration.Position);

        return registrations
            .Select(registration => new StudentRegistrationListItemDto(
                registration.EventId,
                registration.Title,
                registration.Category,
                registration.StartsAt,
                registration.EndsAt,
                registration.Location,
                registration.CoverImageKey,
                registration.Status,
                registration.IsCancelled,
                registration.RegisteredAt,
                waitlistPositions.TryGetValue(registration.Id, out var position)
    ? position
    : null))
            .ToArray();
    }

    public async Task<EventParticipantsDto?> GetEventParticipantsAsync(
        Guid eventId,
        string currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateRequest(eventId, currentUserId);

        var organizerId = await dbContext.Events
            .AsNoTracking()
            .Where(eventEntity => eventEntity.Id == eventId)
            .Select(eventEntity => eventEntity.OrganizerId)
            .SingleOrDefaultAsync(cancellationToken);
        if (organizerId is null)
        {
            return null;
        }

        if (!isAdmin && organizerId != currentUserId)
        {
            throw new EventRegistrationException(EventRegistrationFailure.Forbidden);
        }

        var registrations = await (
            from registration in dbContext.Registrations.AsNoTracking()
            join student in dbContext.Users.AsNoTracking()
                on registration.UserId equals student.Id
            where registration.EventId == eventId &&
                  (registration.Status == RegistrationStatus.Confirmed ||
                   registration.Status == RegistrationStatus.Waitlisted)
            orderby registration.Status,
                registration.WaitlistEnteredAt,
                registration.Id
            select new
            {
                registration.Status,
                student.FirstName,
                student.LastName,
                student.StudentNumber
            })
            .ToListAsync(cancellationToken);

        var confirmed = registrations
            .Where(registration => registration.Status == RegistrationStatus.Confirmed)
            .Select(registration => new EventParticipantDto(
                registration.FirstName,
                registration.LastName,
                registration.StudentNumber))
            .ToArray();
        var waitlisted = registrations
            .Where(registration => registration.Status == RegistrationStatus.Waitlisted)
            .Select(registration => new EventParticipantDto(
                registration.FirstName,
                registration.LastName,
                registration.StudentNumber))
            .ToArray();

        return new EventParticipantsDto(eventId, confirmed, waitlisted);
    }

    public async Task<bool> CancelRegistrationAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateRequest(eventId, userId);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var eventEntity = await LoadLockedEventAsync(eventId, cancellationToken);
        if (eventEntity is null)
        {
            return false;
        }

        await EnsureStudentAsync(userId, cancellationToken);
        if (eventEntity.IsCancelled)
        {
            throw new EventRegistrationException(EventRegistrationFailure.EventCancelled);
        }

        if (timeProvider.GetUtcNow() >= eventEntity.StartsAt)
        {
            throw new EventRegistrationException(EventRegistrationFailure.EventStarted);
        }

        var registration = await dbContext.Registrations.SingleOrDefaultAsync(
            candidate => candidate.EventId == eventId && candidate.UserId == userId,
            cancellationToken);
        if (registration is null)
        {
            return false;
        }

        if (registration.Status == RegistrationStatus.Cancelled)
        {
            throw new EventRegistrationException(
                EventRegistrationFailure.AlreadyCancelled);
        }

        var wasConfirmed = registration.Status == RegistrationStatus.Confirmed;
        registration.Status = RegistrationStatus.Cancelled;
        registration.WaitlistEnteredAt = null;

        if (wasConfirmed)
        {
            var nextRegistration = await dbContext.Registrations
                .Where(candidate => candidate.EventId == eventId &&
                                    candidate.Status == RegistrationStatus.Waitlisted)
                .OrderBy(candidate => candidate.WaitlistEnteredAt)
                .ThenBy(candidate => candidate.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (nextRegistration is not null)
            {
                nextRegistration.Status = RegistrationStatus.Confirmed;
                nextRegistration.WaitlistEnteredAt = null;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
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

    private async Task EnsureStudentAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var isActiveStudent = await dbContext.Users.AnyAsync(
            user => user.Id == userId &&
                    user.Role == UserRole.Student &&
                    user.AccountStatus == AccountStatus.Active,
            cancellationToken);
        if (!isActiveStudent)
        {
            throw new EventRegistrationException(EventRegistrationFailure.StudentOnly);
        }
    }

    private void EnsureRegistrationAllowed(Event eventEntity)
    {
        if (eventEntity.IsCancelled)
        {
            throw new EventRegistrationException(EventRegistrationFailure.EventCancelled);
        }

        if (timeProvider.GetUtcNow() >= eventEntity.StartsAt)
        {
            throw new EventRegistrationException(EventRegistrationFailure.EventStarted);
        }
    }

    private static void ValidateRequest(Guid eventId, string userId)
    {
        if (eventId == Guid.Empty || string.IsNullOrWhiteSpace(userId))
        {
            throw new EventRegistrationException(EventRegistrationFailure.InvalidRequest);
        }
    }

    private static EventRegistrationDto ToDto(Registration registration) =>
        new(
            registration.Id,
            registration.EventId,
            registration.Status,
            registration.RegisteredAt,
            registration.WaitlistEnteredAt);

}
