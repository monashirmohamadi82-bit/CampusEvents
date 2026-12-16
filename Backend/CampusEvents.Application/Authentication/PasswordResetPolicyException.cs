namespace CampusEvents.Application.Authentication;

public sealed class PasswordResetPolicyException(
    IReadOnlyDictionary<string, string[]> validationErrors)
    : Exception("گذرواژهٔ جدید با الزامات امنیتی مطابقت ندارد.")
{
    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; } =
        validationErrors;
}
