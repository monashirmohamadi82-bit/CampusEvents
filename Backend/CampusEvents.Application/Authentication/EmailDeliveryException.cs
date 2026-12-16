namespace CampusEvents.Application.Authentication;

public sealed class EmailDeliveryException : Exception
{
    public EmailDeliveryException()
        : base("Email delivery is unavailable.")
    {
    }
}
