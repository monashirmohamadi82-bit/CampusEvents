using System.ComponentModel.DataAnnotations;

namespace CampusEvents.Application.Authentication.DTOs;

/// <summary>شناسهٔ ورود و گذرواژهٔ کاربر.</summary>
public sealed record LoginRequest(
    [param: Required(ErrorMessage = "وارد کردن ایمیل یا شماره دانشجویی الزامی است.")]
    [param: StringLength(256, ErrorMessage = "شناسهٔ ورود نمی‌تواند بیشتر از ۲۵۶ نویسه باشد.")]
    string Identifier,
    [param: Required(ErrorMessage = "وارد کردن گذرواژه الزامی است.")]
    string Password);
