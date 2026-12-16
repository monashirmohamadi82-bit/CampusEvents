namespace CampusEvents.Application.Authentication;

public sealed class InvalidPasswordResetException : Exception
{
    public InvalidPasswordResetException()
        : base("کد یا مجوز بازیابی رمز نامعتبر یا منقضی شده است.")
    {
    }
}
