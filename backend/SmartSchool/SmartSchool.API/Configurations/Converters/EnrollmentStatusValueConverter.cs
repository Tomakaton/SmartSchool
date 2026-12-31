using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations.Converters;

/// <summary>
/// Maps <see cref="EnrollmentStatus"/> values to their screaming-case wire and database
/// representation (<c>ACTIVE</c>, <c>ENDED</c>).
/// </summary>
public sealed class EnrollmentStatusValueConverter() : ValueConverter<EnrollmentStatus, string>(
    value => ToWireName(value),
    value => FromWireName(value))
{
    public static readonly EnrollmentStatusValueConverter Instance = new();

    private static string ToWireName(EnrollmentStatus value) => value switch
    {
        EnrollmentStatus.Active => "ACTIVE",
        EnrollmentStatus.Ended => "ENDED",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    private static EnrollmentStatus FromWireName(string value) => value switch
    {
        "ACTIVE" => EnrollmentStatus.Active,
        "ENDED" => EnrollmentStatus.Ended,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
