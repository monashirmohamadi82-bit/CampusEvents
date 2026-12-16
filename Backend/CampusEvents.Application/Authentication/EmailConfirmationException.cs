namespace CampusEvents.Application.Authentication;

public sealed class EmailConfirmationException : Exception
{
    public EmailConfirmationException()
        : base("The email confirmation request is invalid or expired.")
    {
    }
}
