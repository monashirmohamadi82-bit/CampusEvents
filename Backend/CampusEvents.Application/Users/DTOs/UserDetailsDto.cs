using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Users.DTOs;

public sealed record UserDetailsDto(
    string Id,
    string Email,
    string FirstName,
    string LastName,
    UserRole Role,
    bool EmailConfirmed,
    string? StudentNumber,
    string? FieldOfStudy,
    StudyLevel? StudyLevel,
    string? Specialization,
    AccountStatus AccountStatus,
    AccountDeactivationReason? DeactivationReason);
