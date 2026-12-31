namespace SmartSchool.API.Contracts.Teacher;

public sealed record TeacherOfferingStudentResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string? Homeroom);
