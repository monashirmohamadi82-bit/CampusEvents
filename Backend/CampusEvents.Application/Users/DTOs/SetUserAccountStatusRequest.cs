using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Users.DTOs;

/// <summary>وضعیت فعال‌بودن حساب که مدیر تعیین می‌کند.</summary>
public sealed record SetUserAccountStatusRequest
{
    [Required(ErrorMessage = "وضعیت حساب الزامی است.")]
    public required bool? IsActive { get; init; }
}
