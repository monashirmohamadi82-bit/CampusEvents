namespace CampusEvents.Infrastructure.Email;

public sealed record EventNotificationEmailPayload(
    string Subject,
    string TextBody);