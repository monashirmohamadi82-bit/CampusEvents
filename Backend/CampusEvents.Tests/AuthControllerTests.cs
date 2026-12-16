using System.Text.Json;
using CampusEvents.Api.Controllers;
using CampusEvents.Application.Authentication;
using CampusEvents.Application.Authentication.DTOs;
using CampusEvents.Application.Users.DTOs;
using CampusEvents.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CampusEvents.Tests;

public sealed class AuthControllerTests
{
    [Fact]
    public async Task Login_ReturnsAccessTokenAndSetsSecureHttpOnlyRefreshCookie()
    {
        var refreshToken = "opaque-refresh-token";
        var service = new StubAuthenticationService(
            new AuthenticationSessionDto(
                "access-token",
                refreshToken,
                DateTimeOffset.UtcNow.AddMinutes(15),
                DateTimeOffset.UtcNow.AddDays(14),
                new UserDto("user-id", "ava@example.edu", UserRole.Student)));
        var controller = CreateController(service);

        var action = await controller.Login(
            new LoginRequest("ava@example.edu", "correct-password"),
            CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(action.Result);
        var responseJson = JsonSerializer.Serialize(response.Value);
        var cookie = controller.HttpContext.Response.Headers.SetCookie.ToString();

        Assert.DoesNotContain(refreshToken, responseJson);
        Assert.Contains("access-token", responseJson);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(refreshToken, cookie);
    }

    [Fact]
    public async Task Login_UsesSameUnauthorizedResponseForInvalidAndUnconfirmedAccounts()
    {
        var invalidCredentials = await InvokeRejectedLogin(
            new InvalidCredentialsException());
        var unconfirmedEmail = await InvokeRejectedLogin(
            new EmailNotConfirmedException());

        Assert.Equal(invalidCredentials.Status, unconfirmedEmail.Status);
        Assert.Equal(invalidCredentials.Title, unconfirmedEmail.Title);
        Assert.Equal(invalidCredentials.Detail, unconfirmedEmail.Detail);
        Assert.Equal(StatusCodes.Status401Unauthorized, invalidCredentials.Status);
        Assert.Contains("نامعتبر", invalidCredentials.Detail);
    }

    [Fact]
    public async Task Login_ReturnsPersianBadRequestForInvalidInput()
    {
        var controller = CreateController(new StubAuthenticationService
        {
            LoginException = new InvalidLoginRequestException()
        });

        var action = await controller.Login(
            new LoginRequest(string.Empty, string.Empty),
            CancellationToken.None);

        var response = Assert.IsType<BadRequestObjectResult>(action.Result);
        var problem = Assert.IsType<ProblemDetails>(response.Value);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
        Assert.Contains("ورود", problem.Title);
        Assert.Contains("ایمیل", problem.Detail);
    }

    [Fact]
    public void LoginRequest_ValidCredentialsPassMvcValidation()
    {
        var result = ValidateLoginRequest(
            new LoginRequest("ava@example.edu", "correct-password"));

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData("", "correct-password", "وارد کردن ایمیل الزامی است.")]
    [InlineData("invalid-email", "correct-password", "ایمیل واردشده معتبر نیست.")]
    [InlineData("ava@example.edu", "", "وارد کردن گذرواژه الزامی است.")]
    public void LoginRequest_InvalidCredentialsReturnValidationErrors(
        string email,
        string password,
        string expectedError)
    {
        var result = ValidateLoginRequest(new LoginRequest(email, password));

        Assert.False(result.IsValid);
        Assert.Contains(expectedError, result.Errors);
    }

    [Fact]
    public async Task ForgotPassword_ReturnsGenericPersianAcceptedResponse()
    {
        var controller = CreateController(new StubAuthenticationService());

        var action = await controller.ForgotPassword(
            new ForgotPasswordRequest { Email = "ava@example.edu" },
            CancellationToken.None);

        var response = Assert.IsType<AcceptedResult>(action.Result);
        var body = Assert.IsType<PasswordResetRequestResponse>(response.Value);
        Assert.Contains("اگر", body.Message);
        Assert.Contains("ثبت شده باشد", body.Message);
    }

    [Fact]
    public async Task VerifyResetCode_ReturnsTemporaryResetAuthorization()
    {
        var service = new StubAuthenticationService
        {
            ResetCodeResponse = new VerifyResetCodeResponse("temporary-reset-token")
        };
        var controller = CreateController(service);

        var action = await controller.VerifyResetCode(
            new VerifyResetCodeRequest
            {
                Email = "ava@example.edu",
                Code = "012345"
            },
            CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(action.Result);
        var result = Assert.IsType<VerifyResetCodeResponse>(response.Value);
        Assert.Equal("temporary-reset-token", result.ResetToken);
    }

    [Fact]
    public async Task VerifyResetCode_ReturnsPersianErrorForInvalidCode()
    {
        var service = new StubAuthenticationService
        {
            PasswordResetException = new InvalidPasswordResetException()
        };
        var controller = CreateController(service);

        var action = await controller.VerifyResetCode(
            new VerifyResetCodeRequest
            {
                Email = "ava@example.edu",
                Code = "012345"
            },
            CancellationToken.None);

        var response = Assert.IsType<BadRequestObjectResult>(action.Result);
        var problem = Assert.IsType<ProblemDetails>(response.Value);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
        Assert.Contains("نامعتبر", problem.Detail);
    }

    [Fact]
    public async Task ResetPassword_ReturnsNoContentOnSuccess()
    {
        var controller = CreateController(new StubAuthenticationService());

        var result = await controller.ResetPassword(
            new ResetPasswordRequest
            {
                Email = "ava@example.edu",
                ResetToken = "temporary-reset-token",
                NewPassword = "New-Correct1!",
                ConfirmPassword = "New-Correct1!"
            },
            CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    private static LoginValidationResult ValidateLoginRequest(LoginRequest request)
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddControllers()
            .Services
            .BuildServiceProvider();
        var context = new ActionContext(
            new DefaultHttpContext
            {
                RequestServices = services
            },
            new RouteData(),
            new ActionDescriptor(),
            new ModelStateDictionary());
        var validator = services.GetRequiredService<IObjectModelValidator>();

        validator.Validate(context, new ValidationStateDictionary(), string.Empty, request);

        var errors = context.ModelState
            .SelectMany(entry => entry.Value!.Errors)
            .Select(error => error.ErrorMessage)
            .ToArray();

        return new LoginValidationResult(context.ModelState.IsValid, errors);
    }

    private sealed record LoginValidationResult(bool IsValid, string[] Errors);

    private static async Task<ProblemDetails> InvokeRejectedLogin(Exception exception)
    {
        var controller = CreateController(new StubAuthenticationService()
        {
            LoginException = exception
        });
        var action = await controller.Login(
            new LoginRequest("ava@example.edu", "wrong-password"),
            CancellationToken.None);

        var response = Assert.IsType<UnauthorizedObjectResult>(action.Result);
        return Assert.IsType<ProblemDetails>(response.Value);
    }

    private static AuthController CreateController(
        IAuthenticationService authenticationService)
    {
        var controller = new AuthController(authenticationService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
        return controller;
    }

    private sealed class StubAuthenticationService(
        AuthenticationSessionDto? session = null) : IAuthenticationService
    {
        public Exception? LoginException { get; init; }

        public Exception? PasswordResetException { get; init; }

        public VerifyResetCodeResponse? ResetCodeResponse { get; init; }

        public Task<UserDto> RegisterStudentAsync(
            RegisterStudentRequest request,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task ConfirmEmailAsync(
            string userId,
            string token,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<AuthenticationSessionDto> LoginAsync(
            LoginRequest request,
            CancellationToken cancellationToken)
        {
            if (LoginException is not null)
            {
                return Task.FromException<AuthenticationSessionDto>(LoginException);
            }

            return Task.FromResult(session!);
        }

        public Task<AuthenticationSessionDto> RefreshAsync(
            string refreshToken,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task LogoutAsync(
            string refreshToken,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RequestPasswordResetAsync(
            ForgotPasswordRequest request,
            CancellationToken cancellationToken) =>
            PasswordResetException is null
                ? Task.CompletedTask
                : Task.FromException(PasswordResetException);

        public Task<VerifyResetCodeResponse> VerifyResetCodeAsync(
            VerifyResetCodeRequest request,
            CancellationToken cancellationToken) =>
            PasswordResetException is not null
                ? Task.FromException<VerifyResetCodeResponse>(PasswordResetException)
                : Task.FromResult(ResetCodeResponse!);

        public Task ResetPasswordAsync(
            ResetPasswordRequest request,
            CancellationToken cancellationToken) =>
            PasswordResetException is null
                ? Task.CompletedTask
                : Task.FromException(PasswordResetException);

        public Task<UserDto?> GetCurrentUserAsync(
            string userId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
