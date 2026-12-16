using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace CampusEvents.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public required string FirstName { get; set; }

    public required string LastName { get; set; }

    public UserRole Role { get; set; }

    public DateTimeOffset? WelcomeEmailAttemptedAtUtc { get; set; }
}
