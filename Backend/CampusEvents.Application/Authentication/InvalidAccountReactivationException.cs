namespace CampusEvents.Application.Authentication;

public sealed class InvalidAccountReactivationException : Exception
{
    public InvalidAccountReactivationException()
        : base("The account reactivation request is invalid or expired.")
    {
    }
}
