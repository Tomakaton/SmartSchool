namespace SmartSchool.API.Contracts.Users;

public sealed record UserInfoResponse(
    string FirstName,
    string LastName,
    string? GovernmentId,
    DateOnly? DateOfBirth,
    string? Gender,
    string? PhoneNumber);
