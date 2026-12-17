using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using CampusEvents.Api.Controllers;
using CampusEvents.Application.Users;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Server.Kestrel;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace CampusEvents.Tests;

public sealed class UserProfileControllerAuthorizationTests
{
    [Fact]
    public async Task MyProfileEndpointsRequireAuthenticationAndUseJwtSubject()
    {
        await using var application = await TestApplication.StartAsync();

        using var anonymousResponse = await application.Client.GetAsync("/api/users/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        using var anonymousUpdateResponse = await application.Client.PutAsJsonAsync(
            "/api/users/me",
            new { firstName = "Ava", lastName = "Student" });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousUpdateResponse.StatusCode);

        application.Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                application.CreateToken("self-user", UserRole.Student));
        using var getResponse = await application.Client.GetAsync("/api/users/me");
        getResponse.EnsureSuccessStatusCode();
        Assert.Equal("self-user", application.ProfileService.LastUserId);

        using var updateResponse = await application.Client.PutAsJsonAsync(
            "/api/users/me",
            new
            {
                userId = "another-user",
                role = UserRole.Admin,
                firstName = "Leila",
                lastName = "Updated"
            });
        updateResponse.EnsureSuccessStatusCode();
        Assert.Equal("self-user", application.ProfileService.LastUserId);
        Assert.Equal(0, application.ProfileService.LastEmailUpdateCount);
        var updateBody = await updateResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Admin", updateBody);
    }

    [Fact]
    public async Task AdminProfileUpdateRejectsNonAdminAndAcceptsAdmin()
    {
        await using var application = await TestApplication.StartAsync();
        application.Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                application.CreateToken("student-id", UserRole.Student));

        using var forbiddenResponse = await application.Client.PutAsJsonAsync(
            "/api/admin/users/target-user",
            new { firstName = "Changed", lastName = "Name" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);
        Assert.Equal(0, application.ProfileService.AdminUpdateCount);

        application.Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                application.CreateToken("admin-id", UserRole.Admin));
        using var successResponse = await application.Client.PutAsJsonAsync(
            "/api/admin/users/target-user",
            new
            {
                email = "ignored@example.edu",
                role = UserRole.Admin,
                firstName = "Changed",
                lastName = "Name"
            });

        successResponse.EnsureSuccessStatusCode();
        Assert.Equal(1, application.ProfileService.AdminUpdateCount);
        Assert.Equal("target-user", application.ProfileService.LastUserId);
        var responseBody = await successResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("ignored@example.edu", responseBody);
        Assert.DoesNotContain("Admin", responseBody);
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
            StubUserProfileService profileService,
            string signingKey)
        {
            this.application = application;
            Client = client;
            ProfileService = profileService;
            this.signingKey = signingKey;
        }

        public HttpClient Client { get; }

        public StubUserProfileService ProfileService { get; }

        public static async Task<TestApplication> StartAsync()
        {
            var signingKey = Convert.ToBase64String(SigningKey);
            var profileService = new StubUserProfileService();
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Testing",
                ApplicationName = typeof(UserProfileController).Assembly.GetName().Name
            });
            builder.WebHost.ConfigureKestrel(options =>
                options.Listen(IPAddress.Loopback, 0));
            builder.Services.AddSingleton<IUserProfileService>(profileService);
            builder.Services.AddSingleton<IAccountStatusService>(
                new StubAccountStatusService());
            builder.Services.AddSingleton<IUserManagementService>(
                new StubUserManagementService());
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
            builder.Services
                .AddControllers()
                .AddApplicationPart(typeof(UserProfileController).Assembly);
            builder.Services.Configure<ApiBehaviorOptions>(options =>
                options.InvalidModelStateResponseFactory = context =>
                    new BadRequestObjectResult(new ProblemDetails
                    {
                        Status = StatusCodes.Status400BadRequest,
                        Title = "اطلاعات ارسالی معتبر نیست.",
                        Detail = "لطفاً اطلاعات را بررسی کنید."
                    }));

            var application = builder.Build();
            application.UseAuthentication();
            application.UseAuthorization();
            application.MapControllers();
            await application.StartAsync();

            var address = application.Services
                .GetRequiredService<IServer>()
                .Features
                .Get<IServerAddressesFeature>()!
                .Addresses
                .Single();
            var client = new HttpClient { BaseAddress = new Uri(address) };
            return new TestApplication(application, client, profileService, signingKey);
        }

        public string CreateToken(string subject, UserRole role)
        {
            var now = DateTime.UtcNow;
            var token = new JwtSecurityToken(
                issuer: "CampusEvents.Tests",
                audience: "CampusEvents.Tests",
                claims:
                [
                    new Claim(JwtRegisteredClaimNames.Sub, subject),
                    new Claim("role", role.ToString())
                ],
                notBefore: now.AddSeconds(-1),
                expires: now.AddMinutes(5),
                signingCredentials: new SigningCredentials(
                    new SymmetricSecurityKey(Convert.FromBase64String(signingKey)),
                    SecurityAlgorithms.HmacSha256));

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await application.DisposeAsync();
        }
    }

    private sealed class StubUserProfileService : IUserProfileService
    {
        public string? LastUserId { get; private set; }

        public int LastEmailUpdateCount { get; private set; }

        public int AdminUpdateCount { get; private set; }

        public Task<UserProfileDto?> GetProfileAsync(
            string userId,
            CancellationToken cancellationToken)
        {
            LastUserId = userId;
            return Task.FromResult<UserProfileDto?>(
                new UserProfileDto(
                    userId,
                    "Ava",
                    "Student",
                    "ava@example.edu",
                    UserRole.Student,
                    "123456",
                    "Computer Science",
                    StudyLevel.Bachelor,
                    null,
                    AccountStatus.Active,
                    null));
        }

        public Task<UserProfileUpdateResponse?> UpdateOwnProfileAsync(
            string userId,
            UpdateOwnProfileRequest request,
            CancellationToken cancellationToken)
        {
            LastUserId = userId;
            if (request.Email is not null)
            {
                LastEmailUpdateCount++;
            }

            var profile = new UserProfileDto(
                userId,
                request.FirstName,
                request.LastName,
                "ava@example.edu",
                UserRole.Student,
                request.StudentNumber ?? "123456",
                request.FieldOfStudy ?? "Computer Science",
                request.StudyLevel ?? StudyLevel.Bachelor,
                request.Specialization,
                AccountStatus.Active,
                null);
            return Task.FromResult<UserProfileUpdateResponse?>(
                new UserProfileUpdateResponse(profile, null));
        }

        public Task<UserProfileDto?> UpdateUserNamesAsync(
            string userId,
            UpdateUserNamesRequest request,
            CancellationToken cancellationToken)
        {
            LastUserId = userId;
            AdminUpdateCount++;
            return Task.FromResult<UserProfileDto?>(
                new UserProfileDto(
                    userId,
                    request.FirstName,
                    request.LastName,
                    "ava@example.edu",
                    UserRole.Student,
                    request.StudentNumber ?? "123456",
                    request.FieldOfStudy ?? "Computer Science",
                    request.StudyLevel ?? StudyLevel.Bachelor,
                    request.Specialization,
                    AccountStatus.Active,
                    null));
        }
    }

    private sealed class StubAccountStatusService : IAccountStatusService
    {
        public Task<bool> DeactivateOwnStudentAccountAsync(
            string userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<UserAccountStatusDto?> SetAccountStatusByAdminAsync(
            string userId,
            bool isActive,
            CancellationToken cancellationToken) =>
            Task.FromResult<UserAccountStatusDto?>(null);
    }

    private sealed class StubUserManagementService : IUserManagementService
    {
        public Task<UserDto> CreateOrganizerAsync(
            CreateOrganizerRequest request,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<UserDto> ChangeUserRoleAsync(
            string userId,
            ChangeUserRoleRequest request,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<UserDto>> GetUsersAsync(
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<UserDetailsDto?> GetUserByIdAsync(
            string userId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
