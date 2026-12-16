using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>Contains the account identifier and Identity confirmation token.</summary>
public sealed record ConfirmEmailRequest
{
    [Required, StringLength(450)]
    public required string UserId { get; init; }

    [Required, StringLength(4096)]
    public required string Token { get; init; }
}
