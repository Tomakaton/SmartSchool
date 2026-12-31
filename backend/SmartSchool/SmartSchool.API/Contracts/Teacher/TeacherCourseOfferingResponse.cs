namespace SmartSchool.API.Contracts.Teacher;

public sealed record TeacherCourseOfferingResponse(
    Guid Id,
    string Name,
    string CourseName,
    int GradeLevel,
    int Units,
    int StudentCount);
