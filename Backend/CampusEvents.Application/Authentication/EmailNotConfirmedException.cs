namespace CampusEvents.Application.Authentication;

public sealed class EmailNotConfirmedException : Exception
{
    public EmailNotConfirmedException()
        : base("Email confirmation is required before login.")
    {
    }
}
