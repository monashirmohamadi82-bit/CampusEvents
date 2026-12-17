using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using CampusEvents.Api.Controllers;
using CampusEvents.Api.OpenApi;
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

public sealed class AdminUsersControllerAuthorizationTests
{
    [Fact]
    public async Task AdminEndpoints_RejectAnonymousAndNonAdminUsers()
    {
        await using var application = await TestApplication.StartAsync();

        var anonymousResponse = await application.Client.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        application.Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                application.CreateToken(UserRole.Student));
        var studentResponse = await application.Client.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.Forbidden, studentResponse.StatusCode);

        application.Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                application.CreateToken(UserRole.Admin));
        var adminResponse = await application.Client.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        Assert.Equal(1, application.UserManagementService.ListCallCount);
    }

    [Fact]
    public async Task ChangeRoleEndpoint_RejectsAdminRoleAssignment()
    {
        await using var application = await TestApplication.StartAsync();
        application.Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                application.CreateToken(UserRole.Admin));

        using var response = await application.Client.PutAsJsonAsync(
            "/api/admin/users/user-id/role",
            new { role = (int)UserRole.Admin });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("فقط می‌تواند دانشجو یا برگزارکننده باشد", body);
        Assert.Equal(1, application.UserManagementService.ChangeRoleCallCount);
    }

    [Fact]
    public async Task ChangeRoleEndpoint_RejectsUndefinedRoleValue()
    {
        await using var application = await TestApplication.StartAsync();
        application.Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                application.CreateToken(UserRole.Admin));

        using var response = await application.Client.PutAsJsonAsync(
            "/api/admin/users/user-id/role",
            new { role = 99 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, application.UserManagementService.ChangeRoleCallCount);
    }

    [Fact]
    public async Task OpenApiDocument_DeclaresBearerSchemeOnlyForAuthorizedOperations()
    {
        await using var application = await TestApplication.StartAsync();

        using var response = await application.Client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var bearerScheme = root
            .GetProperty("components")
            .GetProperty("securitySchemes")
            .GetProperty("Bearer");

        Assert.Equal("http", bearerScheme.GetProperty("type").GetString());
        Assert.Equal("bearer", bearerScheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", bearerScheme.GetProperty("bearerFormat").GetString());

        var adminUsersOperation = root
            .GetProperty("paths")
            .GetProperty("/api/admin/users")
            .GetProperty("get");
        Assert.True(adminUsersOperation.TryGetProperty("security", out var security));
        Assert.Equal(
            "Bearer",
            security[0].EnumerateObject().Single().Name);

        var publicLoginOperation = root
            .GetProperty("paths")
            .GetProperty("/api/auth/login")
            .GetProperty("post");
        Assert.False(publicLoginOperation.TryGetProperty("security", out _));
    }

    [Fact]
    public async Task CreateOrganizerEndpoint_ValidatesRequestBeforeCallingService()
    {
        await using var application = await TestApplication.StartAsync();
        application.Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                application.CreateToken(UserRole.Admin));

        using var response = await application.Client.PostAsJsonAsync(
            "/api/admin/users/organizers",
            new
            {
                firstName = "",
                lastName = "",
                email = "not-an-email",
                initialPassword = ""
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("اطلاعات ارسالی معتبر نیست", body);
        Assert.Equal(0, application.UserManagementService.CreateOrganizerCallCount);
    }

    private sealed class TestApplication : IAsyncDisposable
    {
        private static readonly byte[] SigningKey =
            RandomNumberGenerator.GetBytes(32);
        private readonly WebApplication application;

        private TestApplication(
            WebApplication application,
            HttpClient client,
            StubUserManagementService userManagementService,
            string signingKey)
        {
            this.application = application;
            Client = client;
            UserManagementService = userManagementService;
            this.signingKey = signingKey;
        }

        private readonly string signingKey;

        public HttpClient Client { get; }

        public StubUserManagementService UserManagementService { get; }

        public static async Task<TestApplication> StartAsync()
        {
            var signingKey = Convert.ToBase64String(SigningKey);
            var userManagementService = new StubUserManagementService();
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Testing",
                ApplicationName = typeof(AdminUsersController).Assembly.GetName().Name
            });
            builder.WebHost.ConfigureKestrel(options =>
                options.Listen(IPAddress.Loopback, 0));
            builder.Services.AddSingleton<IUserManagementService>(userManagementService);
            builder.Services.AddSingleton<IUserProfileService>(
                new StubUserProfileService());
            builder.Services.AddSingleton<IAccountStatusService>(
                new StubAccountStatusService());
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
                .AddApplicationPart(typeof(AdminUsersController).Assembly);
            builder.Services.AddOpenApi(options =>
            {
                options.AddDocumentTransformer<JwtBearerOpenApiTransformer>();
                options.AddOperationTransformer<JwtBearerOpenApiTransformer>();
            });
            builder.Services.Configure<ApiBehaviorOptions>(options =>
                options.InvalidModelStateResponseFactory = context =>
                {
                    var errors = context.ModelState
                        .Where(entry => entry.Value?.Errors.Count > 0)
                        .ToDictionary(
                            entry => entry.Key,
                            _ => new[] { "مقدار واردشده معتبر نیست." });

                    return new BadRequestObjectResult(new ValidationProblemDetails(errors)
                    {
                        Status = StatusCodes.Status400BadRequest,
                        Title = "اطلاعات ارسالی معتبر نیست.",
                        Detail = "لطفاً اطلاعات را بررسی و دوباره ارسال کنید."
                    });
                });

            var application = builder.Build();
            application.UseAuthentication();
            application.UseAuthorization();
            application.MapControllers();
            application.MapOpenApi();
            await application.StartAsync();

            var address = application.Services
                .GetRequiredService<IServer>()
                .Features
                .Get<IServerAddressesFeature>()!
                .Addresses
                .Single();
            var client = new HttpClient { BaseAddress = new Uri(address) };
            return new TestApplication(
                application,
                client,
                userManagementService,
                signingKey);
        }

        public string CreateToken(UserRole role)
        {
            var now = DateTime.UtcNow;
            var token = new JwtSecurityToken(
                issuer: "CampusEvents.Tests",
                audience: "CampusEvents.Tests",
                claims:
                [
                    new Claim(ClaimTypes.NameIdentifier, "test-user"),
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

    private sealed class StubUserManagementService : IUserManagementService
    {
        public int ListCallCount { get; private set; }

        public int ChangeRoleCallCount { get; private set; }

        public int CreateOrganizerCallCount { get; private set; }

        public Task<UserDto> CreateOrganizerAsync(
            CreateOrganizerRequest request,
            CancellationToken cancellationToken)
        {
            CreateOrganizerCallCount++;
            return Task.FromResult(
                new UserDto("organizer-id", request.Email, UserRole.Organizer));
        }

        public Task<UserDto> ChangeUserRoleAsync(
            string userId,
            ChangeUserRoleRequest request,
            CancellationToken cancellationToken)
        {
            ChangeRoleCallCount++;
            if (request.Role == UserRole.Admin)
            {
                return Task.FromException<UserDto>(
                    new UserManagementException(UserManagementFailure.InvalidRole));
            }

            return Task.FromResult(new UserDto(userId, "user@example.edu", request.Role));
        }

        public Task<IReadOnlyList<UserDto>> GetUsersAsync(
            CancellationToken cancellationToken)
        {
            ListCallCount++;
            return Task.FromResult<IReadOnlyList<UserDto>>([]);
        }

        public Task<UserDetailsDto?> GetUserByIdAsync(
            string userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<UserDetailsDto?>(null);
    }

    private sealed class StubUserProfileService : IUserProfileService
    {
        public Task<UserProfileDto?> GetProfileAsync(
            string userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<UserProfileDto?>(null);

        public Task<UserProfileUpdateResponse?> UpdateOwnProfileAsync(
            string userId,
            UpdateOwnProfileRequest request,
            CancellationToken cancellationToken) =>
            Task.FromResult<UserProfileUpdateResponse?>(null);

        public Task<UserProfileDto?> UpdateUserNamesAsync(
            string userId,
            UpdateUserNamesRequest request,
            CancellationToken cancellationToken) =>
            Task.FromResult<UserProfileDto?>(null);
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
}
