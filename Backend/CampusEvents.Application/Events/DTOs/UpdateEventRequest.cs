using System.ComponentModel.DataAnnotations;
using CampusEvents.Domain.Enums;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>اطلاعات و نسخهٔ مورد انتظار برای ویرایش رویداد.</summary>
public sealed record UpdateEventRequest
{
    [Required, StringLength(200, MinimumLength = 1)]
    public required string Title { get; init; }

    [Required, StringLength(4000, MinimumLength = 1)]
    public required string Description { get; init; }

    public EventCategory Category { get; init; }

    public DateTimeOffset StartsAt { get; init; }

    public DateTimeOffset EndsAt { get; init; }

    [Required, StringLength(300, MinimumLength = 1)]
    public required string Location { get; init; }

    [Range(1, int.MaxValue)]
    public int Capacity { get; init; }

    [StringLength(512)]
    public string? CoverImageKey { get; init; }

    [Required]
    public required string RowVersion { get; init; }
}
