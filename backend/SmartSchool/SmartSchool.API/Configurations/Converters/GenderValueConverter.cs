using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations.Converters;

/// <summary>
/// Maps <see cref="Gender"/> values to their screaming-case wire and database representation
/// (<c>MALE</c>, <c>FEMALE</c>, <c>OTHER</c>).
/// </summary>
public sealed class GenderValueConverter() : ValueConverter<Gender, string>(
    gender => ToWireName(gender),
    value => FromWireName(value))
{
    public static readonly GenderValueConverter Instance = new();

    private static string ToWireName(Gender gender) => gender switch
    {
        Gender.Male => "MALE",
        Gender.Female => "FEMALE",
        Gender.Other => "OTHER",
        _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, null)
    };

    private static Gender FromWireName(string value) => value switch
    {
        "MALE" => Gender.Male,
        "FEMALE" => Gender.Female,
        "OTHER" => Gender.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
