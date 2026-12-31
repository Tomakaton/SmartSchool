namespace SmartSchool.API.Contracts.People;

public sealed record InstitutionStudentSummaryResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string? Homeroom);
