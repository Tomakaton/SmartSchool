namespace SmartSchool.API.Contracts.Teacher;

public sealed record AssessmentStudentGradeResponse(
    Guid StudentId,
    string FirstName,
    string LastName,
    int RawScore,
    DateTime RecordedAt);
