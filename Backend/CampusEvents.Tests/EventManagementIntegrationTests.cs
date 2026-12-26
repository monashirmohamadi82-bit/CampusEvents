using System.Security.Cryptography;
using System.Text.Json;
using CampusEvents.Application.Events;
using CampusEvents.Application.Events.DTOs;
using CampusEvents.Domain.Entities;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusEvents.Tests;

public sealed class EventManagementIntegrationTests
{
    [Theory]
    [InlineData(UserRole.Organizer)]
    [InlineData(UserRole.Admin)]
    public async Task CreateEvent_SetsCreatorAndInitialOwnerToCurrentUser(UserRole role)
    {
        await using var database = await EventDatabase.CreateAsync();
        var creator = await database.CreateUserAsync(role);

        using var scope = database.CreateScope();
        var created = await scope.ServiceProvider
            .GetRequiredService<IEventManagementService>()
            .CreateEventAsync(ValidCreateRequest(), creator.Id, CancellationToken.None);

        Assert.Equal(creator.Id, created.CreatedByUserId);
        Assert.Equal(creator.Id, created.OrganizerId);
        Assert.False(created.IsCancelled);
        Assert.False(string.IsNullOrWhiteSpace(created.RowVersion));
    }

    [Fact]
    public async Task PublicQueriesShowAllActiveEventsWhileOrganizerMutationsRemainScoped()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var otherOrganizer = await database.CreateUserAsync(UserRole.Organizer);
        var ownedEvent = await database.CreateEventAsync(organizer.Id);
        var otherEvent = await database.CreateEventAsync(otherOrganizer.Id);

        using var scope = database.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEventManagementService>();
        var events = await service.GetEventsAsync(
            title: null,
            category: null,
            CancellationToken.None);

        Assert.Equal(
            new[] { ownedEvent.Id, otherEvent.Id }.OrderBy(id => id),
            events.Select(eventDto => eventDto.Id).OrderBy(id => id));
        Assert.NotNull(await service.GetEventAsync(
            otherEvent.Id,
            currentStudentId: null,
            CancellationToken.None));

        var updateFailure = await Assert.ThrowsAsync<EventManagementException>(
            () => service.UpdateEventAsync(
                otherEvent.Id,
                ValidUpdateRequest(otherEvent.RowVersion, "تغییر غیرمجاز"),
                organizer.Id,
                isAdmin: false,
                CancellationToken.None));
        Assert.Equal(EventManagementFailure.Forbidden, updateFailure.Failure);

        var cancelFailure = await Assert.ThrowsAsync<EventManagementException>(
            () => service.CancelEventAsync(
                otherEvent.Id,
                new EventVersionRequest { RowVersion = otherEvent.RowVersion },
                organizer.Id,
                isAdmin: false,
                CancellationToken.None));
        Assert.Equal(EventManagementFailure.Forbidden, cancelFailure.Failure);
        Assert.True(await service.CancelEventAsync(
            ownedEvent.Id,
            new EventVersionRequest { RowVersion = ownedEvent.RowVersion },
            organizer.Id,
            isAdmin: false,
            CancellationToken.None));
    }

    [Fact]
    public async Task PublicQueriesHideCancelledEventsWithoutDeletingThem()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var student = await database.CreateUserAsync(UserRole.Student);
        var activeEvent = await database.CreateEventAsync(organizer.Id);
        var cancelledEvent = await database.CreateEventAsync(organizer.Id);
        var pastEvent = await database.CreateEventAsync(
            organizer.Id,
            startsAt: DateTimeOffset.UtcNow.AddDays(-1));
        var registrationId =
            await database.AddRegistrationAsync(cancelledEvent.Id, student.Id);

        using (var scope = database.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IEventManagementService>()
                .CancelEventAsync(
                    cancelledEvent.Id,
                    new EventVersionRequest { RowVersion = cancelledEvent.RowVersion },
                    organizer.Id,
                    isAdmin: false,
                    CancellationToken.None);
        }

        using var verificationScope = database.CreateScope();
        var dbContext = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        var service = verificationScope.ServiceProvider
            .GetRequiredService<IEventManagementService>();

        var events = await service.GetEventsAsync(
            title: null,
            category: null,
            CancellationToken.None);
        Assert.Equal([activeEvent.Id], events.Select(eventDto => eventDto.Id));
        Assert.Null(await service.GetEventAsync(
            cancelledEvent.Id,
            currentStudentId: null,
            CancellationToken.None));
        Assert.Null(await service.GetEventAsync(
            pastEvent.Id,
            currentStudentId: null,
            CancellationToken.None));
        Assert.True(await dbContext.Events
            .Where(eventEntity => eventEntity.Id == cancelledEvent.Id)
            .Select(eventEntity => eventEntity.IsCancelled)
            .SingleAsync());
        Assert.Equal(
            registrationId,
            await dbContext.Registrations
                .Where(registration => registration.EventId == cancelledEvent.Id)
                .Select(registration => registration.Id)
                .SingleAsync());
    }

    [Fact]
    public async Task PublicList_FiltersFutureActiveEventsAndComputesCapacity()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var student = await database.CreateUserAsync(UserRole.Student);
        var upcomingWorkshop = await database.CreateEventAsync(
            organizer.Id,
            capacity: 3,
            title: "کارگاه هوش مصنوعی",
            category: EventCategory.Workshop);
        await database.AddRegistrationAsync(upcomingWorkshop.Id, student.Id);
        await database.AddRegistrationAsync(
            upcomingWorkshop.Id,
            (await database.CreateUserAsync(UserRole.Student)).Id,
            RegistrationStatus.Waitlisted,
            DateTimeOffset.UtcNow);
        await database.CreateEventAsync(
            organizer.Id,
            title: "سمینار دانشگاه",
            category: EventCategory.Seminar);
        await database.CreateEventAsync(
            organizer.Id,
            title: "کارگاه گذشته",
            category: EventCategory.Workshop,
            startsAt: DateTimeOffset.UtcNow.AddDays(-2));
        var cancelledEvent = await database.CreateEventAsync(
            organizer.Id,
            title: "کارگاه لغوشده",
            category: EventCategory.Workshop);
        using (var scope = database.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IEventManagementService>()
                .CancelEventAsync(
                    cancelledEvent.Id,
                    new EventVersionRequest { RowVersion = cancelledEvent.RowVersion },
                    organizer.Id,
                    isAdmin: false,
                    CancellationToken.None);
        }

        using var verificationScope = database.CreateScope();
        var service = verificationScope.ServiceProvider
            .GetRequiredService<IEventManagementService>();
        var allUpcoming = await service.GetEventsAsync(
            title: null,
            category: null,
            CancellationToken.None);
        Assert.Equal(2, allUpcoming.Count);
        Assert.Contains(allUpcoming, item => item.Id == upcomingWorkshop.Id);
        Assert.DoesNotContain(allUpcoming, item => item.Id == cancelledEvent.Id);
        Assert.All(allUpcoming, item => Assert.True(item.StartsAt > DateTimeOffset.UtcNow));

        var titleResults = await service.GetEventsAsync(
            "هوش",
            category: null,
            CancellationToken.None);
        Assert.Equal([upcomingWorkshop.Id], titleResults.Select(item => item.Id));

        var categoryResults = await service.GetEventsAsync(
            title: null,
            EventCategory.Workshop,
            CancellationToken.None);
        Assert.Equal([upcomingWorkshop.Id], categoryResults.Select(item => item.Id));

        var combinedResults = await service.GetEventsAsync(
            "کارگاه",
            EventCategory.Workshop,
            CancellationToken.None);
        Assert.Equal([upcomingWorkshop.Id], combinedResults.Select(item => item.Id));

        var listedWorkshop = Assert.Single(combinedResults);
        Assert.Equal(3, listedWorkshop.Capacity);
        Assert.Equal(1, listedWorkshop.ConfirmedRegistrationCount);
        Assert.Equal(2, listedWorkshop.RemainingCapacity);
    }

    [Fact]
    public async Task EventDetails_ReturnCapacityAndOnlyCurrentStudentsRegistration()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var confirmedStudent = await database.CreateUserAsync(UserRole.Student);
        var firstWaitlistedStudent = await database.CreateUserAsync(UserRole.Student);
        var tiedLaterStudent = await database.CreateUserAsync(UserRole.Student);
        var tiedEarlierStudent = await database.CreateUserAsync(UserRole.Student);
        var unregisteredStudent = await database.CreateUserAsync(UserRole.Student);
        var eventDto = await database.CreateEventAsync(organizer.Id, capacity: 2);
        await database.RegisterAsync(eventDto.Id, confirmedStudent.Id);

        var enteredAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        await database.AddRegistrationAsync(
            eventDto.Id,
            firstWaitlistedStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt);
        await database.AddRegistrationAsync(
            eventDto.Id,
            tiedLaterStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt.AddMinutes(1),
            Guid.Parse("00000000-0000-0000-0000-000000000002"));
        await database.AddRegistrationAsync(
            eventDto.Id,
            tiedEarlierStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt.AddMinutes(1),
            Guid.Parse("00000000-0000-0000-0000-000000000001"));

        using var scope = database.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEventManagementService>();
        var anonymousDetails = await service.GetEventAsync(
            eventDto.Id,
            currentStudentId: null,
            CancellationToken.None);
        var confirmedDetails = await service.GetEventAsync(
            eventDto.Id,
            confirmedStudent.Id,
            CancellationToken.None);
        var unregisteredDetails = await service.GetEventAsync(
            eventDto.Id,
            unregisteredStudent.Id,
            CancellationToken.None);
        var firstWaitlistedDetails = await service.GetEventAsync(
            eventDto.Id,
            firstWaitlistedStudent.Id,
            CancellationToken.None);
        var tiedEarlierDetails = await service.GetEventAsync(
            eventDto.Id,
            tiedEarlierStudent.Id,
            CancellationToken.None);
        var tiedLaterDetails = await service.GetEventAsync(
            eventDto.Id,
            tiedLaterStudent.Id,
            CancellationToken.None);

        Assert.NotNull(anonymousDetails);
        Assert.Null(anonymousDetails.CurrentUserRegistration);
        Assert.Equal(2, anonymousDetails.Capacity);
        Assert.Equal(1, anonymousDetails.ConfirmedRegistrationCount);
        Assert.Equal(1, anonymousDetails.RemainingCapacity);

        Assert.Equal(
            StudentEventRegistrationStatus.Confirmed,
            confirmedDetails!.CurrentUserRegistration!.Status);
        Assert.Null(confirmedDetails.CurrentUserRegistration.WaitlistPosition);
        Assert.Equal(
            StudentEventRegistrationStatus.NotRegistered,
            unregisteredDetails!.CurrentUserRegistration!.Status);
        Assert.Equal(
            StudentEventRegistrationStatus.Waitlisted,
            firstWaitlistedDetails!.CurrentUserRegistration!.Status);
        Assert.Equal(1, firstWaitlistedDetails.CurrentUserRegistration.WaitlistPosition);
        Assert.Equal(
            2,
            tiedEarlierDetails!.CurrentUserRegistration!.WaitlistPosition);
        Assert.Equal(
            3,
            tiedLaterDetails!.CurrentUserRegistration!.WaitlistPosition);
    }

    [Fact]
    public async Task PublicList_RejectsInvalidCategoryAndOverlongTitle()
    {
        await using var database = await EventDatabase.CreateAsync();
        using var scope = database.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEventManagementService>();

        var invalidCategory = await Assert.ThrowsAsync<EventManagementException>(
            () => service.GetEventsAsync(
                title: null,
                (EventCategory)999,
                CancellationToken.None));
        var overlongTitle = await Assert.ThrowsAsync<EventManagementException>(
            () => service.GetEventsAsync(
                new string('x', 201),
                category: null,
                CancellationToken.None));

        Assert.Equal(EventManagementFailure.InvalidRequest, invalidCategory.Failure);
        Assert.Equal(EventManagementFailure.InvalidRequest, overlongTitle.Failure);
    }

    [Fact]
    public async Task ManagedEventList_IsOwnerScopedIncludesCancelledEventsAndOnlyReturnsCounts()
    {
        await using var database = await EventDatabase.CreateAsync();
        var firstOrganizer = await database.CreateUserAsync(UserRole.Organizer);
        var secondOrganizer = await database.CreateUserAsync(UserRole.Organizer);
        var admin = await database.CreateUserAsync(UserRole.Admin);
        var confirmedStudent = await database.CreateUserAsync(UserRole.Student);
        var waitlistedStudent = await database.CreateUserAsync(UserRole.Student);
        var cancelledEventStudent = await database.CreateUserAsync(UserRole.Student);
        var firstEvent = await database.CreateEventAsync(firstOrganizer.Id, capacity: 1);
        var cancelledEvent = await database.CreateEventAsync(secondOrganizer.Id);
        await database.AddRegistrationAsync(
            firstEvent.Id,
            confirmedStudent.Id,
            RegistrationStatus.Confirmed);
        await database.AddRegistrationAsync(
            firstEvent.Id,
            waitlistedStudent.Id,
            RegistrationStatus.Waitlisted,
            DateTimeOffset.UtcNow);
        await database.AddRegistrationAsync(
            cancelledEvent.Id,
            cancelledEventStudent.Id,
            RegistrationStatus.Confirmed);

        using (var scope = database.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IEventManagementService>()
                .CancelEventAsync(
                    cancelledEvent.Id,
                    new EventVersionRequest { RowVersion = cancelledEvent.RowVersion },
                    secondOrganizer.Id,
                    isAdmin: false,
                    CancellationToken.None);
        }

        using var verificationScope = database.CreateScope();
        var service = verificationScope.ServiceProvider
            .GetRequiredService<IEventManagementService>();
        var organizerEvents = await service.GetManagedEventsAsync(
            firstOrganizer.Id,
            isAdmin: false,
            organizerId: null,
            CancellationToken.None);
        Assert.Equal([firstEvent.Id], organizerEvents.Select(item => item.Id));
        Assert.Equal(1, organizerEvents[0].ConfirmedRegistrationCount);
        Assert.Equal(1, organizerEvents[0].WaitlistedRegistrationCount);
        Assert.False(organizerEvents[0].IsCancelled);

        var forbidden = await Assert.ThrowsAsync<EventManagementException>(
            () => service.GetManagedEventsAsync(
                firstOrganizer.Id,
                isAdmin: false,
                secondOrganizer.Id,
                CancellationToken.None));
        Assert.Equal(EventManagementFailure.Forbidden, forbidden.Failure);

        var allAdminEvents = await service.GetManagedEventsAsync(
            admin.Id,
            isAdmin: true,
            organizerId: null,
            CancellationToken.None);
        Assert.Equal(2, allAdminEvents.Count);
        var adminFilteredEvents = await service.GetManagedEventsAsync(
            admin.Id,
            isAdmin: true,
            organizerId: secondOrganizer.Id,
            CancellationToken.None);
        var listedCancelledEvent = Assert.Single(adminFilteredEvents);
        Assert.Equal(cancelledEvent.Id, listedCancelledEvent.Id);
        Assert.True(listedCancelledEvent.IsCancelled);
        Assert.Equal(1, listedCancelledEvent.ConfirmedRegistrationCount);
        Assert.Equal(0, listedCancelledEvent.WaitlistedRegistrationCount);

        var responseJson = JsonSerializer.Serialize(allAdminEvents);
        Assert.DoesNotContain(confirmedStudent.Id, responseJson);
        Assert.DoesNotContain(waitlistedStudent.Id, responseJson);
        Assert.DoesNotContain(cancelledEventStudent.Id, responseJson);
        Assert.DoesNotContain(confirmedStudent.Email!, responseJson);
    }

    [Fact]
    public async Task EventParticipants_EnforcesOwnershipSeparatesStatusesAndOrdersWaitlist()
    {
        await using var database = await EventDatabase.CreateAsync();
        var owner = await database.CreateUserAsync(UserRole.Organizer);
        var otherOrganizer = await database.CreateUserAsync(UserRole.Organizer);
        var admin = await database.CreateUserAsync(UserRole.Admin);
        var confirmedStudent = await database.CreateUserAsync(
            UserRole.Student,
            firstName: "Confirmed",
            studentNumber: "C-100");
        var firstWaitlistedStudent = await database.CreateUserAsync(
            UserRole.Student,
            firstName: "FirstWaitlisted",
            studentNumber: "W-100");
        var tiedLaterStudent = await database.CreateUserAsync(
            UserRole.Student,
            firstName: "TiedLater",
            studentNumber: "W-300");
        var tiedEarlierStudent = await database.CreateUserAsync(
            UserRole.Student,
            firstName: "TiedEarlier",
            studentNumber: "W-200");
        var cancelledStudent = await database.CreateUserAsync(
            UserRole.Student,
            firstName: "Cancelled",
            studentNumber: "X-100");
        var adminEventStudent = await database.CreateUserAsync(
            UserRole.Student,
            firstName: "AdminEvent",
            studentNumber: "A-100");
        var ownedEvent = await database.CreateEventAsync(owner.Id);
        var otherEvent = await database.CreateEventAsync(otherOrganizer.Id);
        await database.AddRegistrationAsync(
            ownedEvent.Id,
            confirmedStudent.Id,
            RegistrationStatus.Confirmed);

        var enteredAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        await database.AddRegistrationAsync(
            ownedEvent.Id,
            firstWaitlistedStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt);
        await database.AddRegistrationAsync(
            ownedEvent.Id,
            tiedLaterStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt.AddMinutes(1),
            Guid.Parse("00000000-0000-0000-0000-000000000002"));
        await database.AddRegistrationAsync(
            ownedEvent.Id,
            tiedEarlierStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt.AddMinutes(1),
            Guid.Parse("00000000-0000-0000-0000-000000000001"));
        await database.AddRegistrationAsync(
            ownedEvent.Id,
            cancelledStudent.Id,
            RegistrationStatus.Cancelled);
        await database.AddRegistrationAsync(
            otherEvent.Id,
            adminEventStudent.Id,
            RegistrationStatus.Confirmed);

        using var scope = database.CreateScope();
        var service = scope.ServiceProvider
            .GetRequiredService<IEventRegistrationService>();
        var ownerParticipants = await service.GetEventParticipantsAsync(
            ownedEvent.Id,
            owner.Id,
            isAdmin: false,
            CancellationToken.None);

        Assert.NotNull(ownerParticipants);
        Assert.Equal(
            [confirmedStudent.StudentNumber],
            ownerParticipants.Confirmed.Select(student => student.StudentNumber));
        Assert.Equal(
            ["W-100", "W-200", "W-300"],
            ownerParticipants.Waitlisted.Select(student => student.StudentNumber));
        Assert.DoesNotContain(
            ownerParticipants.Confirmed.Concat(ownerParticipants.Waitlisted),
            student => student.StudentNumber == cancelledStudent.StudentNumber);

        var forbidden = await Assert.ThrowsAsync<EventRegistrationException>(
            () => service.GetEventParticipantsAsync(
                otherEvent.Id,
                owner.Id,
                isAdmin: false,
                CancellationToken.None));
        Assert.Equal(EventRegistrationFailure.Forbidden, forbidden.Failure);

        var adminParticipants = await service.GetEventParticipantsAsync(
            otherEvent.Id,
            admin.Id,
            isAdmin: true,
            CancellationToken.None);
        Assert.Equal(
            [adminEventStudent.StudentNumber],
            adminParticipants!.Confirmed.Select(student => student.StudentNumber));

        Assert.Null(await service.GetEventParticipantsAsync(
            Guid.NewGuid(),
            admin.Id,
            isAdmin: true,
            CancellationToken.None));

        var serializedResponse = JsonSerializer.Serialize(ownerParticipants);
        Assert.DoesNotContain(confirmedStudent.Id, serializedResponse);
        Assert.DoesNotContain(confirmedStudent.Email!, serializedResponse);
        Assert.DoesNotContain("PasswordHash", serializedResponse);
    }

    [Fact]
    public async Task AdminCanManageAllEventsAndReassignOwnerWithoutChangingCreator()
    {
        await using var database = await EventDatabase.CreateAsync();
        var creator = await database.CreateUserAsync(UserRole.Organizer);
        var admin = await database.CreateUserAsync(UserRole.Admin);
        var newOrganizer = await database.CreateUserAsync(UserRole.Organizer);
        var eventDto = await database.CreateEventAsync(creator.Id);

        using var scope = database.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEventManagementService>();
        Assert.NotNull(await service.GetEventAsync(
            eventDto.Id,
            currentStudentId: null,
            CancellationToken.None));

        var adminUpdated = await service.UpdateEventAsync(
            eventDto.Id,
            ValidUpdateRequest(eventDto.RowVersion, "ویرایش مدیر"),
            admin.Id,
            isAdmin: true,
            CancellationToken.None);
        Assert.NotNull(adminUpdated);

        var reassigned = await service.ChangeEventOrganizerAsync(
            eventDto.Id,
            new ChangeEventOrganizerRequest
            {
                OrganizerId = newOrganizer.Id,
                RowVersion = adminUpdated.RowVersion
            },
            CancellationToken.None);

        Assert.NotNull(reassigned);
        Assert.Equal(creator.Id, reassigned.CreatedByUserId);
        Assert.Equal(newOrganizer.Id, reassigned.OrganizerId);
        Assert.NotNull(await service.GetEventAsync(
            eventDto.Id,
            currentStudentId: null,
            CancellationToken.None));

        var oldOwnerFailure = await Assert.ThrowsAsync<EventManagementException>(
            () => service.UpdateEventAsync(
                eventDto.Id,
                ValidUpdateRequest(reassigned.RowVersion),
                creator.Id,
                isAdmin: false,
                CancellationToken.None));
        Assert.Equal(EventManagementFailure.Forbidden, oldOwnerFailure.Failure);

        Assert.NotNull(await service.UpdateEventAsync(
            eventDto.Id,
            ValidUpdateRequest(reassigned.RowVersion),
            newOrganizer.Id,
            isAdmin: false,
            CancellationToken.None));
    }

    [Fact]
    public async Task UpdateEvent_RejectsInvalidValuesAndCapacityBelowConfirmedRegistrations()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var student = await database.CreateUserAsync(UserRole.Student);
        var secondStudent = await database.CreateUserAsync(UserRole.Student);
        var eventDto = await database.CreateEventAsync(organizer.Id);
        await database.AddRegistrationAsync(eventDto.Id, student.Id);
        await database.AddRegistrationAsync(eventDto.Id, secondStudent.Id);

        using var scope = database.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEventManagementService>();
        await Assert.ThrowsAsync<EventManagementException>(
            () => service.UpdateEventAsync(
                eventDto.Id,
                ValidUpdateRequest(eventDto.RowVersion, capacity: 0),
                organizer.Id,
                isAdmin: false,
                CancellationToken.None));
        await Assert.ThrowsAsync<EventManagementException>(
            () => service.UpdateEventAsync(
                eventDto.Id,
                ValidUpdateRequest(
                    eventDto.RowVersion,
                    startsAt: DateTimeOffset.UtcNow.AddDays(3),
                    endsAt: DateTimeOffset.UtcNow.AddDays(2)),
                organizer.Id,
                isAdmin: false,
                CancellationToken.None));
        await Assert.ThrowsAsync<EventManagementException>(
            () => service.UpdateEventAsync(
                eventDto.Id,
                ValidUpdateRequest(
                    eventDto.RowVersion,
                    category: (EventCategory)999),
                organizer.Id,
                isAdmin: false,
                CancellationToken.None));
        var capacityException = await Assert.ThrowsAsync<EventManagementException>(
            () => service.UpdateEventAsync(
                eventDto.Id,
                ValidUpdateRequest(eventDto.RowVersion, capacity: 1),
                organizer.Id,
                isAdmin: false,
                CancellationToken.None));

        Assert.Equal(
            EventManagementFailure.CapacityBelowConfirmedRegistrations,
            capacityException.Failure);

        await Assert.ThrowsAsync<EventManagementException>(
            () => service.UpdateEventAsync(
                eventDto.Id,
                ValidUpdateRequest(eventDto.RowVersion, " "),
                organizer.Id,
                isAdmin: false,
                CancellationToken.None));
    }

    [Fact]
    public async Task CancelEvent_PreservesEventAndRegistrationHistoryAndPreventsEdits()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var student = await database.CreateUserAsync(UserRole.Student);
        var waitlistedStudent = await database.CreateUserAsync(UserRole.Student);
        var eventDto = await database.CreateEventAsync(organizer.Id, capacity: 1);
        var registrationId = await database.AddRegistrationAsync(eventDto.Id, student.Id);
        var waitlistedRegistrationId = await database.AddRegistrationAsync(
            eventDto.Id,
            waitlistedStudent.Id,
            RegistrationStatus.Waitlisted,
            DateTimeOffset.UtcNow);

        using (var scope = database.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IEventManagementService>()
                .CancelEventAsync(
                    eventDto.Id,
                    new EventVersionRequest { RowVersion = eventDto.RowVersion },
                    organizer.Id,
                    isAdmin: false,
                    CancellationToken.None);
        }

        using (var scope = database.CreateScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            var storedEvent = await dbContext.Events.SingleAsync();
            Assert.True(storedEvent.IsCancelled);
            var storedRegistrations = await dbContext.Registrations
                .OrderBy(registration => registration.Id)
                .ToListAsync();
            Assert.Equal(2, storedRegistrations.Count);
            var confirmedRegistration = Assert.Single(
      storedRegistrations.Where(registration =>
          registration.Id == registrationId));

            var waitlistedRegistration = Assert.Single(
                storedRegistrations.Where(registration =>
                    registration.Id == waitlistedRegistrationId));

            Assert.Equal(
                RegistrationStatus.Confirmed,
                confirmedRegistration.Status);

            Assert.Equal(
                RegistrationStatus.Waitlisted,
                waitlistedRegistration.Status);

            var service = scope.ServiceProvider
                .GetRequiredService<IEventManagementService>();
            Assert.Null(await service.GetEventAsync(
                eventDto.Id,
                currentStudentId: null,
                CancellationToken.None));
            var rowVersion = dbContext.Entry(storedEvent)
                .Property<byte[]>("RowVersion")
                .CurrentValue!;
            await Assert.ThrowsAsync<EventManagementException>(
                () => service.UpdateEventAsync(
                    eventDto.Id,
                    ValidUpdateRequest(Convert.ToBase64String(rowVersion)),
                    organizer.Id,
                    isAdmin: false,
                    CancellationToken.None));
        }
    }

    [Fact]
    public async Task UpdateEvent_RejectsStaleRowVersion()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var eventDto = await database.CreateEventAsync(organizer.Id);
        using var scope = database.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEventManagementService>();

        var updated = await service.UpdateEventAsync(
            eventDto.Id,
            ValidUpdateRequest(eventDto.RowVersion, "نسخهٔ جدید"),
            organizer.Id,
            isAdmin: false,
            CancellationToken.None);
        Assert.NotNull(updated);

        var exception = await Assert.ThrowsAsync<EventManagementException>(
            () => service.UpdateEventAsync(
                eventDto.Id,
                ValidUpdateRequest(eventDto.RowVersion, "نسخهٔ قدیمی"),
                organizer.Id,
                isAdmin: false,
                CancellationToken.None));

        Assert.Equal(EventManagementFailure.ConcurrencyConflict, exception.Failure);
    }

    [Fact]
    public async Task ConcurrentUpdatesWithSameRowVersion_AcceptOnlyOneChange()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var eventDto = await database.CreateEventAsync(organizer.Id);
        var startGate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<EventManagementFailure?> TryUpdateAsync(string title)
        {
            using var scope = database.CreateScope();
            var service = scope.ServiceProvider
                .GetRequiredService<IEventManagementService>();
            await startGate.Task;
            try
            {
                await service.UpdateEventAsync(
                    eventDto.Id,
                    ValidUpdateRequest(eventDto.RowVersion, title),
                    organizer.Id,
                    isAdmin: false,
                    CancellationToken.None);
                return null;
            }
            catch (EventManagementException exception)
            {
                return exception.Failure;
            }
        }

        var firstUpdate = TryUpdateAsync("نسخهٔ اول");
        var secondUpdate = TryUpdateAsync("نسخهٔ دوم");
        startGate.SetResult(true);
        var results = await Task.WhenAll(firstUpdate, secondUpdate);

        Assert.Single(results, result => result is null);
        Assert.Equal(
            EventManagementFailure.ConcurrencyConflict,
            Assert.Single(results, result => result is not null));
    }

    [Fact]
    public async Task ChangeEventOrganizer_RequiresAnActiveOrganizer()
    {
        await using var database = await EventDatabase.CreateAsync();
        var creator = await database.CreateUserAsync(UserRole.Admin);
        var student = await database.CreateUserAsync(UserRole.Student);
        var eventDto = await database.CreateEventAsync(creator.Id);
        using var scope = database.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEventManagementService>();

        var exception = await Assert.ThrowsAsync<EventManagementException>(
            () => service.ChangeEventOrganizerAsync(
                eventDto.Id,
                new ChangeEventOrganizerRequest
                {
                    OrganizerId = student.Id,
                    RowVersion = eventDto.RowVersion
                },
                CancellationToken.None));

        Assert.Equal(EventManagementFailure.InvalidOrganizer, exception.Failure);
    }

    [Fact]
    public async Task Registration_EnforcesCapacityWaitlistPromotionAndRecordReuse()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var firstStudent = await database.CreateUserAsync(UserRole.Student);
        var secondStudent = await database.CreateUserAsync(UserRole.Student);
        var eventDto = await database.CreateEventAsync(organizer.Id, capacity: 1);

        var first = await database.RegisterAsync(eventDto.Id, firstStudent.Id);
        var second = await database.RegisterAsync(eventDto.Id, secondStudent.Id);
        Assert.Equal(RegistrationStatus.Confirmed, first.Status);
        Assert.Equal(RegistrationStatus.Waitlisted, second.Status);
        Assert.NotNull(second.WaitlistEnteredAt);

        var duplicate = await Assert.ThrowsAsync<EventRegistrationException>(
            () => database.RegisterAsync(eventDto.Id, secondStudent.Id));
        Assert.Equal(
            EventRegistrationFailure.AlreadyRegistered,
            duplicate.Failure);

        Assert.True(await database.CancelRegistrationAsync(
            eventDto.Id,
            firstStudent.Id));
        using (var scope = database.CreateScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            var promoted = await dbContext.Registrations.SingleAsync(
                registration => registration.UserId == secondStudent.Id);
            Assert.Equal(RegistrationStatus.Confirmed, promoted.Status);
            Assert.Null(promoted.WaitlistEnteredAt);
        }

        var reactivated = await database.RegisterAsync(eventDto.Id, firstStudent.Id);
        Assert.Equal(first.Id, reactivated.Id);
        Assert.Equal(RegistrationStatus.Waitlisted, reactivated.Status);
        Assert.NotNull(reactivated.WaitlistEnteredAt);
        Assert.True(reactivated.WaitlistEnteredAt > second.WaitlistEnteredAt);

        Assert.True(await database.CancelRegistrationAsync(
            eventDto.Id,
            secondStudent.Id));
        using var verificationScope = database.CreateScope();
        var verificationContext = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        var finalFirst = await verificationContext.Registrations.SingleAsync(
            registration => registration.UserId == firstStudent.Id);
        Assert.Equal(RegistrationStatus.Confirmed, finalFirst.Status);
        Assert.Equal(2, await verificationContext.Registrations.CountAsync());
    }

    [Fact]
    public async Task ConcurrentRegistrations_NeverExceedSqlServerCapacity()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var students = new List<ApplicationUser>();
        for (var index = 0; index < 12; index++)
        {
            students.Add(await database.CreateUserAsync(UserRole.Student));
        }

        var eventDto = await database.CreateEventAsync(organizer.Id, capacity: 3);
        var startGate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = students.Select(async student =>
        {
            await startGate.Task;
            return await database.RegisterAsync(eventDto.Id, student.Id);
        }).ToArray();

        startGate.SetResult(true);
        await Task.WhenAll(tasks);

        using var scope = database.CreateScope();
        var dbContext = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        Assert.Equal(
            3,
            await dbContext.Registrations.CountAsync(
                registration => registration.EventId == eventDto.Id &&
                                registration.Status == RegistrationStatus.Confirmed));
        Assert.Equal(
            9,
            await dbContext.Registrations.CountAsync(
                registration => registration.EventId == eventDto.Id &&
                                registration.Status == RegistrationStatus.Waitlisted));
    }

    [Fact]
    public async Task WaitlistPromotion_UsesEntryTimeThenRegistrationId()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var confirmedStudent = await database.CreateUserAsync(UserRole.Student);
        var earlierStudent = await database.CreateUserAsync(UserRole.Student);
        var tiedLaterIdStudent = await database.CreateUserAsync(UserRole.Student);
        var tiedEarlierIdStudent = await database.CreateUserAsync(UserRole.Student);
        var eventDto = await database.CreateEventAsync(organizer.Id, capacity: 1);
        var confirmed = await database.RegisterAsync(eventDto.Id, confirmedStudent.Id);

        var enteredAt = DateTimeOffset.UtcNow.AddMinutes(-10);
        await database.AddRegistrationAsync(
            eventDto.Id,
            earlierStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt);
        await database.AddRegistrationAsync(
            eventDto.Id,
            tiedLaterIdStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt.AddMinutes(1),
            Guid.Parse("00000000-0000-0000-0000-000000000002"));
        await database.AddRegistrationAsync(
            eventDto.Id,
            tiedEarlierIdStudent.Id,
            RegistrationStatus.Waitlisted,
            enteredAt.AddMinutes(1),
            Guid.Parse("00000000-0000-0000-0000-000000000001"));

        Assert.True(await database.CancelRegistrationAsync(
            eventDto.Id,
            confirmedStudent.Id));
        using (var scope = database.CreateScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            Assert.Equal(
                RegistrationStatus.Confirmed,
                (await dbContext.Registrations.SingleAsync(
                    registration => registration.UserId == earlierStudent.Id)).Status);
        }

        Assert.True(await database.CancelRegistrationAsync(
            eventDto.Id,
            earlierStudent.Id));
        using var verificationScope = database.CreateScope();
        var verificationContext = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        Assert.Equal(
            RegistrationStatus.Confirmed,
            (await verificationContext.Registrations.SingleAsync(
                registration => registration.UserId == tiedEarlierIdStudent.Id)).Status);
        Assert.Equal(
            RegistrationStatus.Waitlisted,
            (await verificationContext.Registrations.SingleAsync(
                registration => registration.UserId == tiedLaterIdStudent.Id)).Status);
        Assert.Equal(RegistrationStatus.Confirmed, confirmed.Status);
    }

    [Fact]
    public async Task RegistrationAndCancellation_RejectStartedOrCancelledEvents()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var student = await database.CreateUserAsync(UserRole.Student);
        var secondStudent = await database.CreateUserAsync(UserRole.Student);
        var eventDto = await database.CreateEventAsync(organizer.Id);
        await database.RegisterAsync(eventDto.Id, student.Id);

        using (var scope = database.CreateScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            var eventEntity = await dbContext.Events.SingleAsync(
                candidate => candidate.Id == eventDto.Id);
            eventEntity.StartsAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            eventEntity.EndsAt = DateTimeOffset.UtcNow.AddHours(1);
            await dbContext.SaveChangesAsync();
        }

        var registrationServiceFailure = await Assert.ThrowsAsync<EventRegistrationException>(
            () => database.RegisterAsync(eventDto.Id, secondStudent.Id));
        Assert.Equal(
            EventRegistrationFailure.EventStarted,
            registrationServiceFailure.Failure);
        var cancellationFailure = await Assert.ThrowsAsync<EventRegistrationException>(
            () => database.CancelRegistrationAsync(eventDto.Id, student.Id));
        Assert.Equal(
            EventRegistrationFailure.EventStarted,
            cancellationFailure.Failure);

        var cancelledEvent = await database.CreateEventAsync(organizer.Id);
        var cancelledVersion = cancelledEvent.RowVersion;
        using (var scope = database.CreateScope())
        {
            var eventService = scope.ServiceProvider
                .GetRequiredService<IEventManagementService>();
            await eventService.CancelEventAsync(
                cancelledEvent.Id,
                new EventVersionRequest { RowVersion = cancelledVersion },
                organizer.Id,
                isAdmin: false,
                CancellationToken.None);
        }

        var cancelledFailure = await Assert.ThrowsAsync<EventRegistrationException>(
            () => database.RegisterAsync(cancelledEvent.Id, student.Id));
        Assert.Equal(
            EventRegistrationFailure.EventCancelled,
            cancelledFailure.Failure);
    }

    [Fact]
    public async Task RegistrationService_RejectsNonStudentAndInactiveStudent()
    {
        await using var database = await EventDatabase.CreateAsync();
        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var admin = await database.CreateUserAsync(UserRole.Admin);
        var inactiveStudent = await database.CreateUserAsync(UserRole.Student);
        var eventDto = await database.CreateEventAsync(organizer.Id);

        var exception = await Assert.ThrowsAsync<EventRegistrationException>(
            () => database.RegisterAsync(eventDto.Id, admin.Id));
        Assert.Equal(EventRegistrationFailure.StudentOnly, exception.Failure);

        using (var scope = database.CreateScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            var user = await dbContext.Users.SingleAsync(
                candidate => candidate.Id == inactiveStudent.Id);
            user.AccountStatus = AccountStatus.Inactive;
            user.DeactivationReason = AccountDeactivationReason.Admin;
            await dbContext.SaveChangesAsync();
        }

        var inactiveException = await Assert.ThrowsAsync<EventRegistrationException>(
            () => database.RegisterAsync(eventDto.Id, inactiveStudent.Id));
        Assert.Equal(
            EventRegistrationFailure.StudentOnly,
            inactiveException.Failure);
    }

    [Fact]
    public async Task GetMyRegistrations_ReturnsHistoryAndPreservesCancelledEventRegistrationStatus()
    {
        await using var database = await EventDatabase.CreateAsync();

        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var student = await database.CreateUserAsync(UserRole.Student);

        var confirmedEvent = await database.CreateEventAsync(
            organizer.Id,
            title: "رویداد تأییدشده");

        var waitlistedEvent = await database.CreateEventAsync(
            organizer.Id,
            capacity: 1,
            title: "رویداد فهرست انتظار");

        var cancelledEvent = await database.CreateEventAsync(
            organizer.Id,
            title: "رویداد لغوشده");

        await database.AddRegistrationAsync(
            confirmedEvent.Id,
            student.Id,
            RegistrationStatus.Confirmed);

        await database.AddRegistrationAsync(
            waitlistedEvent.Id,
            student.Id,
            RegistrationStatus.Waitlisted,
            DateTimeOffset.UtcNow);

        await database.AddRegistrationAsync(
            cancelledEvent.Id,
            student.Id,
            RegistrationStatus.Confirmed);

        using (var scope = database.CreateScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IEventManagementService>()
                .CancelEventAsync(
                    cancelledEvent.Id,
                    new EventVersionRequest
                    {
                        RowVersion = cancelledEvent.RowVersion
                    },
                    organizer.Id,
                    isAdmin: false,
                    CancellationToken.None);
        }

        using var verificationScope = database.CreateScope();

        var service = verificationScope.ServiceProvider
            .GetRequiredService<IEventRegistrationService>();

        var registrations = await service.GetMyRegistrationsAsync(
            student.Id,
            CancellationToken.None);

        Assert.Equal(3, registrations.Count);

        var confirmed = Assert.Single(
            registrations.Where(item => item.EventId == confirmedEvent.Id));

        Assert.Equal(RegistrationStatus.Confirmed, confirmed.RegistrationStatus);
        Assert.False(confirmed.IsEventCancelled);
        Assert.Null(confirmed.WaitlistPosition);

        var waitlisted = Assert.Single(
            registrations.Where(item => item.EventId == waitlistedEvent.Id));

        Assert.Equal(RegistrationStatus.Waitlisted, waitlisted.RegistrationStatus);
        Assert.False(waitlisted.IsEventCancelled);
        Assert.Equal(1, waitlisted.WaitlistPosition);

        var cancelled = Assert.Single(
            registrations.Where(item => item.EventId == cancelledEvent.Id));

        Assert.Equal(RegistrationStatus.Confirmed, cancelled.RegistrationStatus);
        Assert.True(cancelled.IsEventCancelled);
        Assert.Null(cancelled.WaitlistPosition);
    }

    [Fact]
    public async Task GetMyRegistrations_ReturnsCorrectWaitlistPositions()
    {
        await using var database = await EventDatabase.CreateAsync();

        var organizer = await database.CreateUserAsync(UserRole.Organizer);
        var student = await database.CreateUserAsync(UserRole.Student);
        var firstWaitlisted = await database.CreateUserAsync(UserRole.Student);

        var eventDto = await database.CreateEventAsync(
            organizer.Id,
            capacity: 1);

        var enteredAt = DateTimeOffset.UtcNow.AddMinutes(-10);

        await database.AddRegistrationAsync(
            eventDto.Id,
            firstWaitlisted.Id,
            RegistrationStatus.Waitlisted,
            enteredAt);

        await database.AddRegistrationAsync(
            eventDto.Id,
            student.Id,
            RegistrationStatus.Waitlisted,
            enteredAt.AddMinutes(1));

        using var scope = database.CreateScope();

        var service = scope.ServiceProvider
            .GetRequiredService<IEventRegistrationService>();

        var registrations = await service.GetMyRegistrationsAsync(
            student.Id,
            CancellationToken.None);

        var registration = Assert.Single(registrations);

        Assert.Equal(RegistrationStatus.Waitlisted, registration.RegistrationStatus);
        Assert.Equal(2, registration.WaitlistPosition);
    }

    [Fact]
    public async Task GetMyRegistrations_ReturnsEmptyListWhenStudentHasNoRegistrations()
    {
        await using var database = await EventDatabase.CreateAsync();

        var student = await database.CreateUserAsync(UserRole.Student);

        using var scope = database.CreateScope();

        var service = scope.ServiceProvider
            .GetRequiredService<IEventRegistrationService>();

        var registrations = await service.GetMyRegistrationsAsync(
            student.Id,
            CancellationToken.None);

        Assert.Empty(registrations);
    }

    private static CreateEventRequest ValidCreateRequest(
        int capacity = 20,
        string title = "رویداد آزمایشی",
        EventCategory category = EventCategory.Seminar,
        DateTimeOffset? startsAt = null) =>
        new()
        {
            Title = title,
            Description = "توضیحات رویداد",
            Category = category,
            StartsAt = startsAt ?? DateTimeOffset.UtcNow.AddDays(2),
            EndsAt = (startsAt ?? DateTimeOffset.UtcNow.AddDays(2)).AddHours(2),
            Location = "دانشگاه کردستان",
            Capacity = capacity
        };

    private static UpdateEventRequest ValidUpdateRequest(
        string rowVersion,
        string title = "رویداد ویرایش‌شده",
        int capacity = 20,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        EventCategory category = EventCategory.Seminar) =>
        new()
        {
            Title = title,
            Description = "توضیحات ویرایش‌شده",
            Category = category,
            StartsAt = startsAt ?? DateTimeOffset.UtcNow.AddDays(3),
            EndsAt = endsAt ?? DateTimeOffset.UtcNow.AddDays(3).AddHours(2),
            Location = "دانشگاه کردستان",
            Capacity = capacity,
            RowVersion = rowVersion
        };

    private sealed class EventDatabase : IAsyncDisposable
    {
        private readonly ServiceProvider serviceProvider;

        private EventDatabase(ServiceProvider serviceProvider) =>
            this.serviceProvider = serviceProvider;

        public static async Task<EventDatabase> CreateAsync()
        {
            var name = $"CampusEventsEvents_{Guid.NewGuid():N}";
            var connectionString =
                $"Server=(localdb)\\MSSQLLocalDB;Database={name};" +
                "Integrated Security=True;TrustServerCertificate=True;" +
                "MultipleActiveResultSets=True";
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:Jwt:SigningKey"] =
                        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                })
                .Build();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddInfrastructure(connectionString, configuration);
            var provider = services.BuildServiceProvider();
            var database = new EventDatabase(provider);
            using var scope = database.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
                .Database.MigrateAsync();
            return database;
        }

        public AsyncServiceScope CreateScope() =>
            serviceProvider.CreateAsyncScope();

        public async Task<ApplicationUser> CreateUserAsync(
            UserRole role,
            string firstName = "Test",
            string? studentNumber = null)
        {
            using var scope = CreateScope();
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();
            var email = $"{Guid.NewGuid():N}@example.edu";
            var user = new ApplicationUser
            {
                FirstName = firstName,
                LastName = "User",
                Email = email,
                UserName = email,
                EmailConfirmed = true,
                Role = role,
                StudentNumber = studentNumber
            };
            var result = await userManager.CreateAsync(user, "Correct-Horse1!");
            Assert.True(result.Succeeded);
            return user;
        }

        public async Task<EventDto> CreateEventAsync(
            string userId,
            int capacity = 20,
            string title = "رویداد آزمایشی",
            EventCategory category = EventCategory.Seminar,
            DateTimeOffset? startsAt = null)
        {
            using var scope = CreateScope();
            return await scope.ServiceProvider
                .GetRequiredService<IEventManagementService>()
                .CreateEventAsync(
                    ValidCreateRequest(capacity, title, category, startsAt),
                    userId,
                    CancellationToken.None);
        }

        public async Task<Guid> AddRegistrationAsync(
            Guid eventId,
            string studentId,
            RegistrationStatus status = RegistrationStatus.Confirmed,
            DateTimeOffset? waitlistEnteredAt = null,
            Guid? registrationId = null)
        {
            using var scope = CreateScope();
            var registration = new Registration
            {
                Id = registrationId ?? Guid.NewGuid(),
                EventId = eventId,
                UserId = studentId,
                Status = status,
                RegisteredAt = DateTimeOffset.UtcNow,
                WaitlistEnteredAt = waitlistEnteredAt
            };
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            dbContext.Registrations.Add(registration);
            await dbContext.SaveChangesAsync();
            return registration.Id;
        }

        public async Task<EventRegistrationDto> RegisterAsync(
            Guid eventId,
            string studentId)
        {
            using var scope = CreateScope();
            return await scope.ServiceProvider
                .GetRequiredService<IEventRegistrationService>()
                .RegisterAsync(eventId, studentId, CancellationToken.None);
        }

        public async Task<bool> CancelRegistrationAsync(
            Guid eventId,
            string studentId)
        {
            using var scope = CreateScope();
            return await scope.ServiceProvider
                .GetRequiredService<IEventRegistrationService>()
                .CancelRegistrationAsync(eventId, studentId, CancellationToken.None);
        }

        public async ValueTask DisposeAsync()
        {
            using (var scope = CreateScope())
            {
                await scope.ServiceProvider
                    .GetRequiredService<ApplicationDbContext>()
                    .Database
                    .EnsureDeletedAsync();
            }

            await serviceProvider.DisposeAsync();
        }
    }
}
