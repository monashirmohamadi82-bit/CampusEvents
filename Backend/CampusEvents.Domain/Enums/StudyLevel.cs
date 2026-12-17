using System.Text.Json.Serialization;

namespace CampusEvents.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StudyLevel
{
    Associate = 1,
    Bachelor = 2,
    Master = 3,
    Doctorate = 4
}
