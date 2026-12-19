using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>شناسهٔ برگزارکنندهٔ جدید و نسخهٔ مورد انتظار رویداد.</summary>
public sealed record ChangeEventOrganizerRequest
{
    [Required, StringLength(450, MinimumLength = 1)]
    public required string OrganizerId { get; init; }

    [Required]
    public required string RowVersion { get; init; }
}
