using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Auth;

public sealed record LoginRequest(
    [param: Required, EmailAddress] string Identifier,
    [param: Required] string Password);

public sealed record LoginResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt);

public sealed record RefreshTokenRequest(
    [param: Required] string RefreshToken);

public sealed record RefreshTokenResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt);

public sealed record LogoutRequest(
    [param: Required] string RefreshToken);
