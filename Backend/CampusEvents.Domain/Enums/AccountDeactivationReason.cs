using System.Text.Json.Serialization;

namespace CampusEvents.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AccountDeactivationReason
{
    Self = 1,
    Admin = 2
}
