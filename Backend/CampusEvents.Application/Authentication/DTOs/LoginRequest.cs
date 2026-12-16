using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Authentication.DTOs;

public sealed record LoginRequest(
    [param: Required(ErrorMessage = "وارد کردن ایمیل الزامی است.")]
    [param: EmailAddress(ErrorMessage = "ایمیل واردشده معتبر نیست.")]
    string Email,
    [param: Required(ErrorMessage = "وارد کردن گذرواژه الزامی است.")]
    string Password);
