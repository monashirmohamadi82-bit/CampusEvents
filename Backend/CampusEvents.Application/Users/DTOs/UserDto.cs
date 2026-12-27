using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Users.DTOs;

public sealed record UserDto(
    string Id,
    string Email,
    UserRole Role,
    string FirstName = "",
    string LastName = "",
    bool EmailConfirmed = false,
    AccountStatus AccountStatus = AccountStatus.Active,
    string? StudentNumber = null,
    string? FieldOfStudy = null,
    StudyLevel? StudyLevel = null,
    string? Specialization = null);