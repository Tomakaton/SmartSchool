using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Student;

public sealed record StudentGradeAssessmentResponse(
    Guid Id,
    string Name,
    AssessmentType Type,
    int Weight,
    int MaxScore,
    string CourseName,
    string InstructorName);

public sealed record StudentGradeResponse(
    Guid Id,
    int Score,
    StudentGradeAssessmentResponse Assessment);
