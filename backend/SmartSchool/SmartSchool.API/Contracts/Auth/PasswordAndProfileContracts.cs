using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Auth;

public sealed record ChangePasswordRequest(
    [param: Required] string CurrentPassword,
    [param: Required, MinLength(12)] string NewPassword);

public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName);
