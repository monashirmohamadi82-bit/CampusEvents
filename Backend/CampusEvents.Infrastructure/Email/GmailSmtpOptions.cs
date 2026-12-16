namespace CampusEvents.Infrastructure.Email;

public sealed class GmailSmtpOptions
{
    public const string SectionName = "Email:Gmail";

    public string? SenderAddress { get; set; }

    public string? AppPassword { get; set; }
}
