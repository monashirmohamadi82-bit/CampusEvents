using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Events.DTOs;

/// <summary>نسخهٔ مورد انتظار رویداد برای عملیات تغییردهنده.</summary>
public sealed record EventVersionRequest
{
    [Required]
    public required string RowVersion { get; init; }
}
