using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Contracts.Auth;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Services;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Authentication endpoints: login, refresh-token rotation, logout, activation, recovery, and
/// password changes.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AuthController(
    IAuthService authService,
    IUserIdentityService userIdentityService) : ControllerBase
{
    /// <summary>Returns basic identity information about the currently authenticated user.</summary>
    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await userIdentityService.GetCurrentUserAsync(userId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Authenticates a user and returns an access/refresh token pair.</summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Exchanges a valid refresh token for a new token pair. The presented token is revoked.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<RefreshTokenResponse>> RefreshToken(
        RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.RefreshTokenAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Revokes the presented refresh token's family, ending all sessions derived from that login.
    /// Idempotent and anonymous so clients with expired access tokens can still log out cleanly.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<ActionResult> Logout(
        LogoutRequest request,
        CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Completes account activation from a magic-link token and sets the account's first password.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("magic-link/consume")]
    public async Task<ActionResult> ConsumeMagicLink(
        ConsumeMagicLinkRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ConsumeMagicLinkAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>
    /// Starts password recovery. Always returns 204 whether the identifier exists.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<ActionResult> ForgotPassword(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await authService.ForgotPasswordAsync(request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Completes password recovery using a single-use password reset token.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<ActionResult> ResetPassword(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ResetPasswordAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>
    /// Changes the authenticated user's password and revokes their active refresh tokens.
    /// </summary>
    [HttpPost("change-password")]
    public async Task<ActionResult> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await authService.ChangePasswordAsync(userId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    private ObjectResult FailureProblem(string? detail, ResultErrorKind errorKind)
    {
        var (statusCode, title) = errorKind switch
        {
            ResultErrorKind.BadRequest => (StatusCodes.Status400BadRequest, "Bad request."),
            ResultErrorKind.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized."),
            ResultErrorKind.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden."),
            ResultErrorKind.NotFound => (StatusCodes.Status404NotFound, "Not found."),
            ResultErrorKind.Conflict => (StatusCodes.Status409Conflict, "Conflict."),
            _ => (StatusCodes.Status422UnprocessableEntity, "Unprocessable entity.")
        };

        return Problem(detail: detail, statusCode: statusCode, title: title);
    }
}
