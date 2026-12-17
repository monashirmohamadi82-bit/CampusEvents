using System.Text.Json.Serialization;

namespace CampusEvents.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AccountStatus
{
    Active = 1,
    Inactive = 2
}
