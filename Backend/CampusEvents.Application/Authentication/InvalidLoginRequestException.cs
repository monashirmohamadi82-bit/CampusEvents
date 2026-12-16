namespace CampusEvents.Application.Authentication;

public sealed class InvalidLoginRequestException : Exception
{
    public InvalidLoginRequestException()
        : base("The login request is invalid.")
    {
    }
}
