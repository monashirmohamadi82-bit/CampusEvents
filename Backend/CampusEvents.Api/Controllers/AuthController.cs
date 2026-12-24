using CampusEvents.Application.Authentication;
using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Tags("Authentication")]
public sealed class AuthController(IAuthenticationService authenticationService)
    : ControllerBase
{
    private const string RefreshTokenCookieName = "campus_events.refresh_token";
    private const string RefreshTokenCookiePath = "/api/auth";

    /// <summary>Registers a new student account.</summary>
    [HttpPost("register")]
    [ProducesResponseType<UserDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UserDto>> RegisterStudent(
        RegisterStudentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await authenticationService.RegisterStudentAsync(
                request,
                cancellationToken);

            return Accepted(user);
        }
        catch (StudentRegistrationException exception)
            when (exception.Failure == StudentRegistrationFailure.EmailAlreadyInUse)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "ثبت‌نام انجام نشد.",
                Detail = "این نشانی ایمیل برای ساخت حساب قابل استفاده نیست."
            });
        }
        catch (StudentRegistrationException exception)
            when (exception.Failure ==
                  StudentRegistrationFailure.StudentNumberAlreadyInUse)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "ثبت‌نام انجام نشد.",
                Detail = "این شماره دانشجویی قبلاً برای یک حساب کاربری ثبت شده است. برای دسترسی دوباره، فرایند فعال‌سازی همان حساب را دنبال کنید."
            });
        }
        catch (StudentRegistrationException exception)
            when (exception.Failure == StudentRegistrationFailure.ValidationFailed)
        {
            return BadRequest(new ValidationProblemDetails(
                exception.ValidationErrors.ToDictionary(
                    error => error.Key,
                    error => error.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "اطلاعات ثبت‌نام معتبر نیست.",
                Detail = "لطفاً اطلاعات واردشده را بررسی کنید."
            });
        }
        catch (StudentRegistrationException exception)
            when (exception.Failure == StudentRegistrationFailure.PersistenceFailure)
        {
            return Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "ثبت‌نام انجام نشد.",
                detail: "لطفاً بعداً دوباره تلاش کنید.");
        }
        catch (EmailDeliveryException)
        {
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "ثبت‌نام موقتاً در دسترس نیست.",
                detail: "لطفاً بعداً دوباره تلاش کنید.");
        }
    }

    /// <summary>Authenticates a user and returns an access token.</summary>
    [HttpPost("login")]
    [ProducesResponseType<AuthenticationSessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthenticationSessionDto>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var session = await authenticationService.LoginAsync(
                request,
                cancellationToken);

            SetRefreshTokenCookie(session);
            return Ok(session);
        }
        catch (InvalidLoginRequestException)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "اطلاعات ورود معتبر نیست.",
                Detail = "لطفاً ایمیل یا شماره دانشجویی و گذرواژه را بررسی کنید."
            });
        }
        catch (InvalidCredentialsException)
        {
            return LoginRejected();
        }
        catch (EmailNotConfirmedException)
        {
            return LoginRejected();
        }
    }

    /// <summary>Rotates the refresh token and issues a new access token.</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthenticationSessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthenticationSessionDto>> Refresh(
        CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue(
                RefreshTokenCookieName,
                out var refreshToken) ||
            string.IsNullOrWhiteSpace(refreshToken))
        {
            ClearRefreshTokenCookie();
            return LoginRejected();
        }

        try
        {
            var session = await authenticationService.RefreshAsync(
                refreshToken,
                cancellationToken);

            SetRefreshTokenCookie(session);
            return Ok(session);
        }
        catch (InvalidCredentialsException)
        {
            ClearRefreshTokenCookie();
            return LoginRejected();
        }
        catch (EmailNotConfirmedException)
        {
            ClearRefreshTokenCookie();
            return LoginRejected();
        }
    }

    /// <summary>Revokes the refresh token in the request cookie.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(RefreshTokenCookieName, out var refreshToken);
        await authenticationService.LogoutAsync(
            refreshToken ?? string.Empty,
            cancellationToken);
        ClearRefreshTokenCookie();
        return NoContent();
    }

    /// <summary>Confirms a student's email using an ASP.NET Core Identity token.</summary>
    [HttpPost("confirm-email")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail(
        ConfirmEmailRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (request.NewEmail is null)
            {
                await authenticationService.ConfirmEmailAsync(
                    request.UserId,
                    request.Token,
                    cancellationToken);
            }
            else
            {
                await authenticationService.ConfirmEmailChangeAsync(
                    request.UserId,
                    request.NewEmail,
                    request.Token,
                    cancellationToken);
            }

            return NoContent();
        }
        catch (EmailConfirmationException)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "تأیید ایمیل انجام نشد.",
                Detail = "پیوند تأیید نامعتبر، منقضی‌شده یا قبلاً استفاده‌شده است."
            });
        }
    }

    /// <summary>درخواست پیوند فعال‌سازی دوبارهٔ حساب بدون افشای وجود حساب.</summary>
    [HttpPost("request-account-reactivation")]
    [ProducesResponseType<AccountReactivationRequestResponse>(
        StatusCodes.Status202Accepted)]
    public async Task<ActionResult<AccountReactivationRequestResponse>>
        RequestAccountReactivation(
            RequestAccountReactivationRequest request,
            CancellationToken cancellationToken)
    {
        await authenticationService.RequestAccountReactivationAsync(
            request,
            cancellationToken);

        return Accepted(new AccountReactivationRequestResponse(
            "اگر حساب غیرفعال‌شده با این نشانی ایمیل وجود داشته باشد، پیوند فعال‌سازی دوباره ارسال خواهد شد."));
    }

    /// <summary>فعال‌سازی دوبارهٔ حساب با توکن یک‌بارمصرف ایمیلی.</summary>
    [HttpPost("reactivate-account")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReactivateAccount(
        ReactivateAccountRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await authenticationService.ReactivateAccountAsync(
                request.UserId,
                request.Token,
                cancellationToken);
            return NoContent();
        }
        catch (InvalidAccountReactivationException)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "فعال‌سازی دوباره انجام نشد.",
                Detail = "پیوند فعال‌سازی نامعتبر، منقضی یا غیرقابل استفاده است."
            });
        }
    }

    /// <summary>Requests a password-reset code without revealing whether the account exists.</summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType<PasswordResetRequestResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PasswordResetRequestResponse>> ForgotPassword(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await authenticationService.RequestPasswordResetAsync(
            request,
            cancellationToken);

        return Accepted(new PasswordResetRequestResponse(
            "اگر این نشانی ایمیل در سامانه ثبت شده باشد، کد بازیابی برای آن ارسال می‌شود."));
    }

    /// <summary>Verifies a password-reset code and returns a one-time reset authorization.</summary>
    [HttpPost("verify-reset-code")]
    [ProducesResponseType<VerifyResetCodeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<VerifyResetCodeResponse>> VerifyResetCode(
        VerifyResetCodeRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await authenticationService.VerifyResetCodeAsync(
                request,
                cancellationToken);
            return Ok(result);
        }
        catch (InvalidPasswordResetException)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "تأیید کد انجام نشد.",
                Detail = "کد واردشده نامعتبر، منقضی یا قبلاً استفاده شده است."
            });
        }
    }

    /// <summary>Resets a password using the one-time authorization from code verification.</summary>
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await authenticationService.ResetPasswordAsync(
                request,
                cancellationToken);
            return NoContent();
        }
        catch (InvalidPasswordResetException)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "بازیابی گذرواژه انجام نشد.",
                Detail = "مجوز بازیابی نامعتبر، منقضی یا قبلاً استفاده شده است."
            });
        }
        catch (PasswordResetPolicyException exception)
        {
            return BadRequest(new ValidationProblemDetails(
                exception.ValidationErrors.ToDictionary(
                    error => error.Key,
                    error => error.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "گذرواژهٔ جدید پذیرفته نشد.",
                Detail = "لطفاً الزامات امنیتی گذرواژه را رعایت کنید."
            });
        }
    }

    private UnauthorizedObjectResult LoginRejected() =>
        Unauthorized(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "ورود انجام نشد.",
            Detail = "اطلاعات ورود نامعتبر است یا امکان ورود به حساب وجود ندارد."
        });

    private void SetRefreshTokenCookie(AuthenticationSessionDto session) =>
        Response.Cookies.Append(
            RefreshTokenCookieName,
            session.RefreshToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = RefreshTokenCookiePath,
                Expires = session.RefreshTokenExpiresAtUtc,
                IsEssential = true
            });

    private void ClearRefreshTokenCookie() =>
        Response.Cookies.Delete(
            RefreshTokenCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = RefreshTokenCookiePath
            });
}
