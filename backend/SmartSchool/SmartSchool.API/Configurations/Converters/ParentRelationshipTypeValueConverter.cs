using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations.Converters;

/// <summary>
/// Maps <see cref="ParentRelationshipType"/> values to their screaming-case wire and database
/// representation (<c>FATHER</c>, <c>MOTHER</c>, <c>GUARDIAN</c>, <c>OTHER</c>).
/// </summary>
public sealed class ParentRelationshipTypeValueConverter() : ValueConverter<ParentRelationshipType, string>(
    value => ToWireName(value),
    value => FromWireName(value))
{
    public static readonly ParentRelationshipTypeValueConverter Instance = new();

    private static string ToWireName(ParentRelationshipType value) => value switch
    {
        ParentRelationshipType.Father => "FATHER",
        ParentRelationshipType.Mother => "MOTHER",
        ParentRelationshipType.Guardian => "GUARDIAN",
        ParentRelationshipType.Other => "OTHER",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    private static ParentRelationshipType FromWireName(string value) => value switch
    {
        "FATHER" => ParentRelationshipType.Father,
        "MOTHER" => ParentRelationshipType.Mother,
        "GUARDIAN" => ParentRelationshipType.Guardian,
        "OTHER" => ParentRelationshipType.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
