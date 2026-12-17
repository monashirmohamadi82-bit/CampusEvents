using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Infrastructure.Authentication;

public sealed class JwtAccountValidationEvents(
    ApplicationDbContext dbContext) : JwtBearerEvents
{
    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var principal = context.Principal;
        var userId = principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var securityStamp = principal?.FindFirstValue("sst");
        var role = principal?.FindFirstValue("role");
        if (string.IsNullOrWhiteSpace(userId) ||
            string.IsNullOrWhiteSpace(securityStamp) ||
            !Enum.TryParse<UserRole>(role, out var tokenRole))
        {
            context.Fail("The access token is no longer valid.");
            return;
        }

        var isCurrent = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                user => user.Id == userId &&
                        user.AccountStatus == AccountStatus.Active &&
                        user.SecurityStamp == securityStamp &&
                        user.Role == tokenRole,
                context.HttpContext.RequestAborted);

        if (!isCurrent)
        {
            context.Fail("The access token is no longer valid.");
        }
    }
}
