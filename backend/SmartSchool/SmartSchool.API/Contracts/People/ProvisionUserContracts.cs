using System.ComponentModel.DataAnnotations;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.People;

public sealed record ProvisionUserRequest(
    [param: Required, EmailAddress, MaxLength(256)] string Email,
    [param: Required, MaxLength(100)] string FirstName,
    [param: Required, MaxLength(100)] string LastName,
    [param: Required, MaxLength(50)] string Role,
    [param: MaxLength(50)] string? GovernmentId = null,
    DateOnly? DateOfBirth = null,
    Gender? Gender = null,
    [param: MaxLength(32)] string? PhoneNumber = null);

public sealed record ProvisionUserResponse(
    Guid UserId,
    string Email,
    string Role,
    UserProvisioningStatus Status);
