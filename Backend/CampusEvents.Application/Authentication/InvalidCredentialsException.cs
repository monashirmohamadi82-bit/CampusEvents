namespace CampusEvents.Application.Authentication;

public sealed class InvalidCredentialsException : Exception
{
    public InvalidCredentialsException()
        : base("The supplied credentials are invalid.")
    {
    }
}
