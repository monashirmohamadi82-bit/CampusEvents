namespace CampusEvents.Application.Users.DTOs;

/// <summary>نتیجهٔ ویرایش پروفایل و وضعیت درخواست تغییر ایمیل.</summary>
public sealed record UserProfileUpdateResponse(
    UserProfileDto Profile,
    string? PendingEmail);
