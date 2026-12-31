using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations.Converters;

/// <summary>
/// Maps <see cref="LessonEventType"/> values to their screaming-case wire and database
/// representation (<c>ABSENT</c>, <c>LATE</c>).
/// </summary>
public sealed class LessonEventTypeValueConverter() : ValueConverter<LessonEventType, string>(
    value => ToWireName(value),
    value => FromWireName(value))
{
    public static readonly LessonEventTypeValueConverter Instance = new();

    private static string ToWireName(LessonEventType value) => value switch
    {
        LessonEventType.Absent => "ABSENT",
        LessonEventType.Late => "LATE",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    private static LessonEventType FromWireName(string value) => value switch
    {
        "ABSENT" => LessonEventType.Absent,
        "LATE" => LessonEventType.Late,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
