using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using CampusEvents.Api.Controllers;
using CampusEvents.Application.Events;
using CampusEvents.Application.Events.DTOs;
using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace CampusEvents.Tests;

public sealed class EventManagementAuthorizationTests
{
    [Fact]
    public async Task PublicReadEndpoints_AllowAnonymousAndEveryRole()
    {
        await using var application = await TestApplication.StartAsync();

        using var anonymousList = await application.Client.GetAsync("/api/events");
        using var anonymousFilteredList = await application.Client.GetAsync(
            "/api/events?title=رویداد&category=1");
        using var invalidCategory = await application.Client.GetAsync(
            "/api/events?category=not-a-category");
        using var anonymousDetails = await application.Client.GetAsync(
            $"/api/events/{application.EventService.PublicEventId}");
        Assert.Equal(HttpStatusCode.OK, anonymousList.StatusCode);
        Assert.Equal(HttpStatusCode.OK, anonymousFilteredList.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCategory.StatusCode);
        Assert.Equal(HttpStatusCode.OK, anonymousDetails.StatusCode);
        Assert.Equal("رویداد", application.EventService.LastTitle);
        Assert.Equal(EventCategory.Seminar, application.EventService.LastCategory);
        var anonymousDetailsJson = await anonymousDetails.Content.ReadAsStringAsync();
        Assert.DoesNotContain("currentUserRegistration", anonymousDetailsJson);

        application.AuthorizeAs(UserRole.Student);
        using var studentList = await application.Client.GetAsync("/api/events");
        using var studentDetails = await application.Client.GetAsync(
            $"/api/events/{application.EventService.PublicEventId}");
        Assert.Equal(HttpStatusCode.OK, studentList.StatusCode);
        Assert.Equal(HttpStatusCode.OK, studentDetails.StatusCode);
        var studentDetailsJson = await studentDetails.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"NotRegistered\"", studentDetailsJson);

        application.AuthorizeAs(UserRole.Organizer);
        using var organizerList = await application.Client.GetAsync("/api/events");
        using var organizerDetails = await application.Client.GetAsync(
            $"/api/events/{application.EventService.PublicEventId}");
        Assert.Equal(HttpStatusCode.OK, organizerList.StatusCode);
        Assert.Equal(HttpStatusCode.OK, organizerDetails.StatusCode);
        Assert.DoesNotContain(
            "currentUserRegistration",
            await organizerDetails.Content.ReadAsStringAsync());

        application.AuthorizeAs(UserRole.Admin);
        using var adminList = await application.Client.GetAsync("/api/events");
        using var adminDetails = await application.Client.GetAsync(
            $"/api/events/{application.EventService.PublicEventId}");
        Assert.Equal(HttpStatusCode.OK, adminList.StatusCode);
        Assert.Equal(HttpStatusCode.OK, adminDetails.StatusCode);
        Assert.DoesNotContain(
            "currentUserRegistration",
            await adminDetails.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ManagedEventList_RestrictsRolesAndScopesOrganizerRequests()
    {
        await using var application = await TestApplication.StartAsync();

        using var anonymousResponse = await application.Client.GetAsync(
            "/api/events/managed");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        application.AuthorizeAs(UserRole.Student);
        using var studentResponse = await application.Client.GetAsync(
            "/api/events/managed");
        Assert.Equal(HttpStatusCode.Forbidden, studentResponse.StatusCode);
        Assert.Equal(0, application.EventService.ManagedEventsCallCount);

        application.AuthorizeAs(UserRole.Organizer, "own-organizer");
        using var organizerResponse = await application.Client.GetAsync(
            "/api/events/managed");
        Assert.Equal(HttpStatusCode.OK, organizerResponse.StatusCode);
        Assert.Equal("own-organizer", application.EventService.LastManagedUserId);
        Assert.False(application.EventService.LastManagedIsAdmin);

        using var otherOrganizerResponse = await application.Client.GetAsync(
            "/api/events/managed?organizerId=other-organizer");
        Assert.Equal(HttpStatusCode.Forbidden, otherOrganizerResponse.StatusCode);

        application.AuthorizeAs(UserRole.Admin, "admin-user");
        using var adminResponse = await application.Client.GetAsync(
            "/api/events/managed");
        using var filteredAdminResponse = await application.Client.GetAsync(
            "/api/events/managed?organizerId=selected-organizer");
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, filteredAdminResponse.StatusCode);
        Assert.True(application.EventService.LastManagedIsAdmin);
        Assert.Equal("selected-organizer", application.EventService.LastManagedOrganizerId);
    }

    [Fact]
    public async Task EventParticipantsEndpoint_RestrictsAccessAndReturnsSeparateLists()
    {
        await using var application = await TestApplication.StartAsync();
        var participantsUrl =
            $"/api/events/{application.EventService.PublicEventId}/participants";

        using var anonymousResponse = await application.Client.GetAsync(participantsUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        application.AuthorizeAs(UserRole.Student);
        using var studentResponse = await application.Client.GetAsync(participantsUrl);
        Assert.Equal(HttpStatusCode.Forbidden, studentResponse.StatusCode);
        Assert.Equal(0, application.RegistrationService.ParticipantsCallCount);

        application.AuthorizeAs(UserRole.Organizer);
        using var ownerResponse = await application.Client.GetAsync(participantsUrl);
        Assert.Equal(HttpStatusCode.OK, ownerResponse.StatusCode);
        var ownerJson = await ownerResponse.Content.ReadAsStringAsync();
        Assert.Contains("confirmed-student", ownerJson);
        Assert.Contains("waitlisted-student", ownerJson);
        Assert.DoesNotContain("PasswordHash", ownerJson);
        Assert.DoesNotContain("Email", ownerJson);

        application.AuthorizeAs(UserRole.Organizer, "different-organizer");
        using var otherOrganizerResponse = await application.Client.GetAsync(participantsUrl);
        Assert.Equal(HttpStatusCode.Forbidden, otherOrganizerResponse.StatusCode);

        application.AuthorizeAs(UserRole.Admin, "admin-user");
        using var adminResponse = await application.Client.GetAsync(participantsUrl);
        using var missingEventResponse = await application.Client.GetAsync(
            $"/api/events/{Guid.NewGuid()}/participants");
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingEventResponse.StatusCode);
        Assert.True(application.RegistrationService.LastParticipantsIsAdmin);
    }

    [Fact]
    public async Task MutationEndpoints_Return401ForAnonymousAnd403ForStudents()
    {
        await using var application = await TestApplication.StartAsync();
        var eventUrl = $"/api/events/{application.EventService.PublicEventId}";
        var updateRequest = new
        {
            title = "عنوان",
            description = "توضیحات",
            category = EventCategory.Seminar,
            startsAt = DateTimeOffset.UtcNow.AddDays(2),
            endsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
            location = "دانشگاه کردستان",
            capacity = 20,
            rowVersion = Convert.ToBase64String(new byte[8])
        };
        var cancelRequest = new { rowVersion = Convert.ToBase64String(new byte[8]) };
        var createRequest = new
        {
            title = "عنوان",
            description = "توضیحات",
            category = EventCategory.Seminar,
            startsAt = DateTimeOffset.UtcNow.AddDays(2),
            endsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
            location = "دانشگاه کردستان",
            capacity = 20
        };

        using var anonymousCreate = await application.Client.PostAsJsonAsync(
            "/api/events",
            createRequest);
        using var anonymousUpdate = await application.Client.PutAsJsonAsync(
            eventUrl,
            updateRequest);
        using var anonymousCancel = await application.Client.PostAsJsonAsync(
            $"{eventUrl}/cancel",
            cancelRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCancel.StatusCode);

        application.AuthorizeAs(UserRole.Student);
        using var studentCreate = await application.Client.PostAsJsonAsync(
            "/api/events",
            createRequest);
        using var studentUpdate = await application.Client.PutAsJsonAsync(
            eventUrl,
            updateRequest);
        using var studentCancel = await application.Client.PostAsJsonAsync(
            $"{eventUrl}/cancel",
            cancelRequest);
        using var studentTransfer = await application.Client.PutAsJsonAsync(
            $"{eventUrl}/organizer",
            new
            {
                organizerId = "target-organizer",
                rowVersion = Convert.ToBase64String(new byte[8])
            });
        Assert.Equal(HttpStatusCode.Forbidden, studentCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, studentUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, studentCancel.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, studentTransfer.StatusCode);

        Assert.Equal(0, application.EventService.CreateCallCount);
        Assert.Equal(0, application.EventService.UpdateCallCount);
        Assert.Equal(0, application.EventService.CancelCallCount);
        Assert.Equal(0, application.EventService.ChangeOrganizerCallCount);
    }

    [Fact]
    public async Task OrganizerCanCreateAndMutateButCannotChangeOwner()
    {
        await using var application = await TestApplication.StartAsync();
        application.AuthorizeAs(UserRole.Organizer);

        using var createResponse = await application.Client.PostAsJsonAsync(
            "/api/events",
            new
            {
                title = "عنوان",
                description = "توضیحات",
                category = EventCategory.Seminar,
                startsAt = DateTimeOffset.UtcNow.AddDays(2),
                endsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
                location = "دانشگاه کردستان",
                capacity = 20
            });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.Equal("test-user", application.EventService.CreatedByUserId);

        using var updateResponse = await application.Client.PutAsJsonAsync(
            $"/api/events/{application.EventService.PublicEventId}",
            new
            {
                title = "عنوان",
                description = "توضیحات",
                category = EventCategory.Seminar,
                startsAt = DateTimeOffset.UtcNow.AddDays(2),
                endsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
                location = "دانشگاه کردستان",
                capacity = 20,
                rowVersion = Convert.ToBase64String(new byte[8])
            });
        using var cancelResponse = await application.Client.PostAsJsonAsync(
            $"/api/events/{application.EventService.PublicEventId}/cancel",
            new { rowVersion = Convert.ToBase64String(new byte[8]) });
        using var transferResponse = await application.Client.PutAsJsonAsync(
            $"/api/events/{application.EventService.PublicEventId}/organizer",
            new
            {
                organizerId = "target-organizer",
                rowVersion = Convert.ToBase64String(new byte[8])
            });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancelResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, transferResponse.StatusCode);
        Assert.Equal(1, application.EventService.UpdateCallCount);
        Assert.Equal(1, application.EventService.CancelCallCount);
        Assert.Equal(0, application.EventService.ChangeOrganizerCallCount);
    }

    [Fact]
    public async Task AdminCanCreateEditCancelAndChangeEventOrganizer()
    {
        await using var application = await TestApplication.StartAsync();
        application.AuthorizeAs(UserRole.Admin);

        using var createResponse = await application.Client.PostAsJsonAsync(
            "/api/events",
            new
            {
                title = "عنوان",
                description = "توضیحات",
                category = EventCategory.Seminar,
                startsAt = DateTimeOffset.UtcNow.AddDays(2),
                endsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
                location = "دانشگاه کردستان",
                capacity = 20
            });
        using var updateResponse = await application.Client.PutAsJsonAsync(
            $"/api/events/{application.EventService.PublicEventId}",
            new
            {
                title = "عنوان",
                description = "توضیحات",
                category = EventCategory.Seminar,
                startsAt = DateTimeOffset.UtcNow.AddDays(2),
                endsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
                location = "دانشگاه کردستان",
                capacity = 20,
                rowVersion = Convert.ToBase64String(new byte[8])
            });
        using var cancelResponse = await application.Client.PostAsJsonAsync(
            $"/api/events/{application.EventService.PublicEventId}/cancel",
            new { rowVersion = Convert.ToBase64String(new byte[8]) });
        using var transferResponse = await application.Client.PutAsJsonAsync(
            $"/api/events/{application.EventService.PublicEventId}/organizer",
            new
            {
                organizerId = "target-organizer",
                rowVersion = Convert.ToBase64String(new byte[8])
            });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancelResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, transferResponse.StatusCode);
        Assert.Equal("test-user", application.EventService.CreatedByUserId);
        Assert.Equal(1, application.EventService.UpdateCallCount);
        Assert.Equal(1, application.EventService.CancelCallCount);
        Assert.Equal(1, application.EventService.ChangeOrganizerCallCount);
    }

    [Fact]
    public async Task OrganizerCannotEditOrCancelAnotherOrganizersEvent()
    {
        await using var application = await TestApplication.StartAsync();
        application.AuthorizeAs(UserRole.Organizer, "different-organizer");
        var eventUrl = $"/api/events/{application.EventService.PublicEventId}";

        using var updateResponse = await application.Client.PutAsJsonAsync(
            eventUrl,
            new
            {
                title = "عنوان",
                description = "توضیحات",
                category = EventCategory.Seminar,
                startsAt = DateTimeOffset.UtcNow.AddDays(2),
                endsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
                location = "دانشگاه کردستان",
                capacity = 20,
                rowVersion = Convert.ToBase64String(new byte[8])
            });
        using var cancelResponse = await application.Client.PostAsJsonAsync(
            $"{eventUrl}/cancel",
            new { rowVersion = Convert.ToBase64String(new byte[8]) });

        Assert.Equal(HttpStatusCode.Forbidden, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cancelResponse.StatusCode);
    }

    [Fact]
    public async Task RegistrationEndpoints_AllowOnlyStudents()
    {
        await using var application = await TestApplication.StartAsync();
        var eventUrl = $"/api/events/{application.EventService.PublicEventId}";

        using var anonymousRegister = await application.Client.PostAsync(
            $"{eventUrl}/registrations",
            content: null);
        using var anonymousStatus = await application.Client.GetAsync(
            $"{eventUrl}/registrations/me");
        using var anonymousCancel = await application.Client.DeleteAsync(
            $"{eventUrl}/registrations/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousRegister.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousStatus.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCancel.StatusCode);

        application.AuthorizeAs(UserRole.Organizer);
        using var organizerRegister = await application.Client.PostAsync(
            $"{eventUrl}/registrations",
            content: null);
        using var organizerStatus = await application.Client.GetAsync(
            $"{eventUrl}/registrations/me");
        using var organizerCancel = await application.Client.DeleteAsync(
            $"{eventUrl}/registrations/me");
        Assert.Equal(HttpStatusCode.Forbidden, organizerRegister.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, organizerStatus.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, organizerCancel.StatusCode);

        application.AuthorizeAs(UserRole.Admin);
        using var adminRegister = await application.Client.PostAsync(
            $"{eventUrl}/registrations",
            content: null);
        Assert.Equal(HttpStatusCode.Forbidden, adminRegister.StatusCode);

        application.AuthorizeAs(UserRole.Student, "student-user");
        using var studentRegister = await application.Client.PostAsync(
            $"{eventUrl}/registrations",
            content: null);
        using var studentStatus = await application.Client.GetAsync(
            $"{eventUrl}/registrations/me");
        using var studentCancel = await application.Client.DeleteAsync(
            $"{eventUrl}/registrations/me");

        Assert.Equal(HttpStatusCode.OK, studentRegister.StatusCode);
        Assert.Equal(HttpStatusCode.OK, studentStatus.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, studentCancel.StatusCode);
        Assert.Equal(1, application.RegistrationService.RegisterCallCount);
        Assert.Equal(1, application.RegistrationService.GetCallCount);
        Assert.Equal(1, application.RegistrationService.CancelCallCount);
        Assert.Equal("student-user", application.RegistrationService.LastUserId);
    }

    private sealed class TestApplication : IAsyncDisposable
    {
        private static readonly byte[] SigningKey =
            RandomNumberGenerator.GetBytes(32);
        private readonly WebApplication application;
        private readonly string signingKey;

        private TestApplication(
            WebApplication application,
            HttpClient client,
            StubEventManagementService eventService,
            StubEventRegistrationService registrationService,
            string signingKey)
        {
            this.application = application;
            Client = client;
            EventService = eventService;
            RegistrationService = registrationService;
            this.signingKey = signingKey;
        }

        public HttpClient Client { get; }

        public StubEventManagementService EventService { get; }

        public StubEventRegistrationService RegistrationService { get; }

        public static async Task<TestApplication> StartAsync()
        {
            var signingKey = Convert.ToBase64String(SigningKey);
            var eventService = new StubEventManagementService();
            var registrationService = new StubEventRegistrationService(
                eventService.PublicEventId);
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Testing",
                ApplicationName = typeof(EventsController).Assembly.GetName().Name
            });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Services
                .AddControllers()
                .AddApplicationPart(typeof(EventsController).Assembly);
            builder.Services.AddSingleton<IEventManagementService>(eventService);
            builder.Services.AddSingleton<IEventRegistrationService>(registrationService);
            builder.Services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(
                            Convert.FromBase64String(signingKey)),
                        ValidateIssuer = true,
                        ValidIssuer = "CampusEvents.Tests",
                        ValidateAudience = true,
                        ValidAudience = "CampusEvents.Tests",
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.Zero,
                        RoleClaimType = "role"
                    };
                });
            builder.Services.AddAuthorization();

            var app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            await app.StartAsync();

            var server = app.Services.GetRequiredService<IServer>();
            var address = server.Features
                .Get<IServerAddressesFeature>()!
                .Addresses
                .Single();
            return new TestApplication(
                app,
                new HttpClient { BaseAddress = new Uri(address) },
                eventService,
                registrationService,
                signingKey);
        }

        public void AuthorizeAs(UserRole role, string userId = "test-user")
        {
            Client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", CreateToken(role, userId));
        }

        private string CreateToken(UserRole role, string userId)
        {
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim("role", role.ToString())
            };
            var credentials = new SigningCredentials(
                new SymmetricSecurityKey(Convert.FromBase64String(signingKey)),
                SecurityAlgorithms.HmacSha256);
            var token = new JwtSecurityToken(
                "CampusEvents.Tests",
                "CampusEvents.Tests",
                claims,
                DateTime.UtcNow.AddMinutes(-1),
                DateTime.UtcNow.AddMinutes(5),
                credentials);
            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await application.StopAsync();
            await application.DisposeAsync();
        }
    }

    private sealed class StubEventManagementService : IEventManagementService
    {
        private readonly EventDto publicEvent = new(
            Guid.NewGuid(),
            "رویداد نمونه",
            "توضیحات",
            EventCategory.Seminar,
            DateTimeOffset.UtcNow.AddDays(2),
            DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
            "دانشگاه کردستان",
            20,
            "creator",
            "test-user",
            false,
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            Convert.ToBase64String(new byte[8]));

        public int ChangeOrganizerCallCount { get; private set; }

        public int CreateCallCount { get; private set; }

        public int UpdateCallCount { get; private set; }

        public int CancelCallCount { get; private set; }

        public Guid PublicEventId => publicEvent.Id;

        public string? CreatedByUserId { get; private set; }

        public int ManagedEventsCallCount { get; private set; }

        public string? LastManagedUserId { get; private set; }

        public bool LastManagedIsAdmin { get; private set; }

        public string? LastManagedOrganizerId { get; private set; }

        public string? LastTitle { get; private set; }

        public EventCategory? LastCategory { get; private set; }

        public Task<bool> UpdateEventImageAsync(
            Guid eventId,
            string imageKey,
            string userId,
            bool isAdmin,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<EventListItemDto>> GetEventsAsync(
            string? title,
            EventCategory? category,
            CancellationToken cancellationToken) =>
            GetEventsResult(title, category);

        private Task<IReadOnlyList<EventListItemDto>> GetEventsResult(
            string? title,
            EventCategory? category)
        {
            LastTitle = title;
            LastCategory = category;
            return Task.FromResult<IReadOnlyList<EventListItemDto>>(
            [
                new EventListItemDto(
                    publicEvent.Id,
                    publicEvent.Title,
                    publicEvent.Description,
                    publicEvent.Category,
                    publicEvent.StartsAt,
                    publicEvent.EndsAt,
                    publicEvent.Location,
                    publicEvent.Capacity,
                    0,
                    publicEvent.CoverImageKey)
            ]);
        }

        public Task<IReadOnlyList<ManagedEventDto>> GetManagedEventsAsync(
            string currentUserId,
            bool isAdmin,
            string? organizerId,
            CancellationToken cancellationToken)
        {
            ManagedEventsCallCount++;
            LastManagedUserId = currentUserId;
            LastManagedIsAdmin = isAdmin;
            LastManagedOrganizerId = organizerId;
            if (!isAdmin &&
                organizerId is not null &&
                organizerId != currentUserId)
            {
                throw new EventManagementException(EventManagementFailure.Forbidden);
            }

            return Task.FromResult<IReadOnlyList<ManagedEventDto>>(
            [
                new ManagedEventDto(
                    publicEvent.Id,
                    publicEvent.Title,
                    publicEvent.Category,
                    publicEvent.StartsAt,
                    publicEvent.EndsAt,
                    publicEvent.Location,
                    publicEvent.Capacity,
                    ConfirmedRegistrationCount: 0,
                    WaitlistedRegistrationCount: 0,
                    IsCancelled: true,
                    CoverImageKey: publicEvent.CoverImageKey)
            ]);
        }

        public Task<EventDetailsDto?> GetEventAsync(
            Guid eventId,
            string? currentStudentId,
            CancellationToken cancellationToken) =>
            Task.FromResult<EventDetailsDto?>(
                eventId == publicEvent.Id
                    ? new EventDetailsDto(
                        publicEvent.Id,
                        publicEvent.Title,
                        publicEvent.Description,
                        publicEvent.Category,
                        publicEvent.StartsAt,
                        publicEvent.EndsAt,
                        publicEvent.Location,
                        publicEvent.Capacity,
                        0,
                        publicEvent.Capacity,
                        publicEvent.CoverImageKey,
                        currentStudentId is null
                            ? null
                            : new StudentEventRegistrationDto(
                                StudentEventRegistrationStatus.NotRegistered,
                                null))
                    : null);

        public Task<EventDto?> GetManagedEventAsync(
            Guid eventId,
            string userId,
            bool isAdmin,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (eventId != publicEvent.Id)
            {
                return Task.FromResult<EventDto?>(null);
            }

            if (!isAdmin && publicEvent.OrganizerId != userId)
            {
                throw new EventManagementException(
                    EventManagementFailure.Forbidden);
            }

            return Task.FromResult<EventDto?>(publicEvent);
        }

        public Task<EventDto> CreateEventAsync(
            CreateEventRequest request,
            string userId,
            CancellationToken cancellationToken)
        {
            CreateCallCount++;
            CreatedByUserId = userId;
            return Task.FromResult(publicEvent with
            {
                Title = request.Title,
                CreatedByUserId = userId,
                OrganizerId = userId
            });
        }

        public Task<EventDto?> UpdateEventAsync(
            Guid eventId,
            UpdateEventRequest request,
            string userId,
            bool isAdmin,
            CancellationToken cancellationToken)
        {
            UpdateCallCount++;
            if (!isAdmin && userId != publicEvent.OrganizerId)
            {
                throw new EventManagementException(EventManagementFailure.Forbidden);
            }

            return Task.FromResult<EventDto?>(publicEvent with
            {
                Title = request.Title
            });
        }

        public Task<bool> CancelEventAsync(
            Guid eventId,
            EventVersionRequest request,
            string userId,
            bool isAdmin,
            CancellationToken cancellationToken)
        {
            CancelCallCount++;
            if (!isAdmin && userId != publicEvent.OrganizerId)
            {
                throw new EventManagementException(EventManagementFailure.Forbidden);
            }

            return Task.FromResult(true);
        }

        public Task<EventDto?> ChangeEventOrganizerAsync(
            Guid eventId,
            ChangeEventOrganizerRequest request,
            CancellationToken cancellationToken)
        {
            ChangeOrganizerCallCount++;
            return Task.FromResult<EventDto?>(publicEvent with
            {
                OrganizerId = request.OrganizerId
            });
        }
    }

    private sealed class StubEventRegistrationService : IEventRegistrationService
    {
        private readonly EventRegistrationDto registration;

        public StubEventRegistrationService(Guid eventId)
        {
            registration = new EventRegistrationDto(
                Guid.NewGuid(),
                eventId,
                RegistrationStatus.Confirmed,
                DateTimeOffset.UtcNow,
                null);
        }

        public int RegisterCallCount { get; private set; }

        public int GetCallCount { get; private set; }

        public int CancelCallCount { get; private set; }

        public string? LastUserId { get; private set; }

        public int ParticipantsCallCount { get; private set; }

        public bool LastParticipantsIsAdmin { get; private set; }

        public Task<EventRegistrationDto> RegisterAsync(
            Guid eventId,
            string userId,
            CancellationToken cancellationToken)
        {
            RegisterCallCount++;
            LastUserId = userId;
            return Task.FromResult(registration with { EventId = eventId });
        }

        public Task<EventRegistrationDto?> GetRegistrationAsync(
            Guid eventId,
            string userId,
            CancellationToken cancellationToken)
        {
            GetCallCount++;
            LastUserId = userId;
            return Task.FromResult<EventRegistrationDto?>(
                registration with { EventId = eventId });
        }

        public Task<EventParticipantsDto?> GetEventParticipantsAsync(
            Guid eventId,
            string currentUserId,
            bool isAdmin,
            CancellationToken cancellationToken)
        {
            ParticipantsCallCount++;
            LastUserId = currentUserId;
            LastParticipantsIsAdmin = isAdmin;
            if (eventId != registration.EventId)
            {
                return Task.FromResult<EventParticipantsDto?>(null);
            }

            if (!isAdmin && currentUserId != "test-user")
            {
                throw new EventRegistrationException(
                    EventRegistrationFailure.Forbidden);
            }

            return Task.FromResult<EventParticipantsDto?>(
                new EventParticipantsDto(
                    eventId,
                    [new EventParticipantDto("نام", "خانوادگی", "confirmed-student")],
                    [new EventParticipantDto("نام", "خانوادگی", "waitlisted-student")]));
        }

        public Task<IReadOnlyList<StudentRegistrationListItemDto>> GetMyRegistrationsAsync(
    string userId,
    CancellationToken cancellationToken)
        {
            LastUserId = userId;

            return Task.FromResult<IReadOnlyList<StudentRegistrationListItemDto>>(
                Array.Empty<StudentRegistrationListItemDto>());
        }

        public Task<bool> CancelRegistrationAsync(
            Guid eventId,
            string userId,
            CancellationToken cancellationToken)
        {
            CancelCallCount++;
            LastUserId = userId;
            return Task.FromResult(true);
        }
    }
}
