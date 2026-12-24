using System.IdentityModel.Tokens.Jwt;
using System.Text;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Events;
using CampusEvents.Application.Users;
using CampusEvents.Infrastructure.Authentication;
using CampusEvents.Infrastructure.Email;
using CampusEvents.Infrastructure.Events;
using CampusEvents.Infrastructure.Identity;
using CampusEvents.Infrastructure.Persistence;
using CampusEvents.Infrastructure.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace CampusEvents.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        IConfiguration configuration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<ApplicationDbContext>(
            options => options.UseSqlServer(connectionString));

        services.TryAddSingleton(TimeProvider.System);
        services.AddDataProtection();

        var jwtOptions =
            configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new();
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                options => Encoding.UTF8.GetByteCount(options.SigningKey) >= 32,
                "Authentication:Jwt:SigningKey must contain at least 32 UTF-8 bytes.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Issuer) &&
                           !string.IsNullOrWhiteSpace(options.Audience),
                "JWT issuer and audience must be configured.")
            .Validate(
                options => options.AccessTokenLifetimeMinutes is > 0 and <= 60 &&
                           options.RefreshTokenLifetimeDays is > 0 and <= 90,
                "JWT and refresh token lifetimes are outside the allowed range.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                var signingKey = Encoding.UTF8.GetByteCount(jwtOptions.SigningKey) >= 32
                    ? new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtOptions.SigningKey))
                    : null;

                options.MapInboundClaims = false;
                options.EventsType = typeof(JwtAccountValidationEvents);
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Email,
                    RoleClaimType = "role",
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
                };
            });
        services.AddScoped<JwtAccountValidationEvents>();
        services.AddAuthorization();

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        services.Configure<GmailSmtpOptions>(
            configuration.GetSection(GmailSmtpOptions.SectionName));
        services.Configure<FrontendOptions>(
            configuration.GetSection(FrontendOptions.SectionName));

        services.AddScoped<IEmailSender, GmailEmailSender>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<IEventManagementService, EventManagementService>();
        services.AddScoped<IEventRegistrationService, EventRegistrationService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IUserProfileService, UserProfileService>();
        services.AddScoped<IAccountStatusService, AccountStatusService>();
        services.AddScoped<JwtTokenService>();
        services.AddScoped<IEmailNotificationOutbox, EmailNotificationOutbox>();
        services.AddScoped<IEventNotificationSender, GmailEventNotificationSender>();

        return services;
    }
}
