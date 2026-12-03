using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Auth;

public sealed record LogoutRequest(
    [param: Required] string RefreshToken);
