namespace CampusEvents.Infrastructure.Authentication;

public sealed class JwtOptions
{
    public const string SectionName = "Authentication:Jwt";

    public string SigningKey { get; set; } = string.Empty;

    public string Issuer { get; set; } = "CampusEvents";

    public string Audience { get; set; } = "CampusEvents.Client";

    public int AccessTokenLifetimeMinutes { get; set; } = 15;

    public int RefreshTokenLifetimeDays { get; set; } = 14;
}
