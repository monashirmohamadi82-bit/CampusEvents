using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>Information required to register a student account.</summary>
public sealed record RegisterStudentRequest
{
    [Required, StringLength(100)]
    public required string FirstName { get; init; }

    [Required, StringLength(100)]
    public required string LastName { get; init; }

    [Required, EmailAddress, StringLength(256)]
    public required string Email { get; init; }

    [Required, StringLength(128)]
    public required string Password { get; init; }
}
