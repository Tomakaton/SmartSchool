using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations.Converters;

/// <summary>
/// Maps <see cref="InstructorRole"/> values to their screaming-snake wire and database
/// representation (<c>PRIMARY</c>, <c>CO_TEACHER</c>, <c>TEACHER_ASSISTANT</c>, <c>SUBSTITUTE</c>).
/// </summary>
public sealed class InstructorRoleValueConverter() : ValueConverter<InstructorRole, string>(
    value => ToWireName(value),
    value => FromWireName(value))
{
    public static readonly InstructorRoleValueConverter Instance = new();

    private static string ToWireName(InstructorRole value) => value switch
    {
        InstructorRole.Primary => "PRIMARY",
        InstructorRole.CoTeacher => "CO_TEACHER",
        InstructorRole.TeacherAssistant => "TEACHER_ASSISTANT",
        InstructorRole.Substitute => "SUBSTITUTE",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    private static InstructorRole FromWireName(string value) => value switch
    {
        "PRIMARY" => InstructorRole.Primary,
        "CO_TEACHER" => InstructorRole.CoTeacher,
        "TEACHER_ASSISTANT" => InstructorRole.TeacherAssistant,
        "SUBSTITUTE" => InstructorRole.Substitute,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
