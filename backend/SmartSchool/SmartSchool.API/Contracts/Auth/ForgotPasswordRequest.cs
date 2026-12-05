using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Auth;

public sealed record ForgotPasswordRequest(
    [param: Required, EmailAddress] string Identifier);
