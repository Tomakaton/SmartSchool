namespace SmartSchool.API.Contracts.Student;

public sealed record StudentFinalOutcomeResponse(
    Guid CourseOfferingId,
    string CourseName,
    int FinalScore,
    int Version,
    DateTime CalculatedAt,
    bool IsFinal);
