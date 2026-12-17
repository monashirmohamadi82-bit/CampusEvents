using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace CampusEvents.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public required string FirstName { get; set; }

    public required string LastName { get; set; }

    public UserRole Role { get; set; }

    public DateTimeOffset? WelcomeEmailAttemptedAtUtc { get; set; }

    public string? StudentNumber { get; set; }

    public string? FieldOfStudy { get; set; }

    public StudyLevel? StudyLevel { get; set; }

    public string? Specialization { get; set; }

    public AccountStatus AccountStatus { get; set; } = AccountStatus.Active;

    public AccountDeactivationReason? DeactivationReason { get; set; }

    public DateTimeOffset? AccountReactivationRequestedAtUtc { get; set; }
}
