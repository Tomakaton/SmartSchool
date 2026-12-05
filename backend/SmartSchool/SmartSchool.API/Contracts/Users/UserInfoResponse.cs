using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Users;

public sealed record UserInfoResponse(
    string FirstName,
    string LastName,
    string? GovernmentId,
    DateOnly? DateOfBirth,
    Gender? Gender,
    string? PhoneNumber);
