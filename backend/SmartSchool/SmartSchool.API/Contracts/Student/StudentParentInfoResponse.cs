namespace SmartSchool.API.Contracts.Student;

public sealed record StudentParentInfoResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string? GovernmentId,
    string? PhoneNumber);
