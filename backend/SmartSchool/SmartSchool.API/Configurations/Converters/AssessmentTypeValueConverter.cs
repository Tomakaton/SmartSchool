using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations.Converters;

/// <summary>
/// Maps <see cref="AssessmentType"/> values to their screaming-case wire and database representation.
/// </summary>
public sealed class AssessmentTypeValueConverter() : ValueConverter<AssessmentType, string>(
    value => ToWireName(value),
    value => FromWireName(value))
{
    public static readonly AssessmentTypeValueConverter Instance = new();

    private static string ToWireName(AssessmentType value) => value switch
    {
        AssessmentType.Test => "TEST",
        AssessmentType.Quiz => "QUIZ",
        AssessmentType.Project => "PROJECT",
        AssessmentType.Homework => "HOMEWORK",
        AssessmentType.Exam => "EXAM",
        AssessmentType.Lab => "LAB",
        AssessmentType.Participation => "PARTICIPATION",
        AssessmentType.Other => "OTHER",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    private static AssessmentType FromWireName(string value) => value switch
    {
        "TEST" => AssessmentType.Test,
        "QUIZ" => AssessmentType.Quiz,
        "PROJECT" => AssessmentType.Project,
        "HOMEWORK" => AssessmentType.Homework,
        "EXAM" => AssessmentType.Exam,
        "LAB" => AssessmentType.Lab,
        "PARTICIPATION" => AssessmentType.Participation,
        "OTHER" => AssessmentType.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
