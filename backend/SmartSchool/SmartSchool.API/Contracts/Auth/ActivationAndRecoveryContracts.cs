using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Auth;

public sealed record ConsumeMagicLinkRequest(
    [param: Required] string Token,
    [param: Required, MinLength(12)] string NewPassword);

public sealed record ForgotPasswordRequest(
    [param: Required, EmailAddress] string Identifier);

public sealed record ResetPasswordRequest(
    [param: Required] string Token,
    [param: Required, MinLength(12)] string NewPassword);
