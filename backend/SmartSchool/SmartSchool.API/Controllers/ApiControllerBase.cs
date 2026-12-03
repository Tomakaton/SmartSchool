using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Contracts.Common;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Shared base controller providing access-token user ID extraction and RFC 7807
/// <see cref="ProblemDetails"/> error mapping.
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected bool TryGetCurrentUserId(out Guid userId)
    {
        var userIdClaim = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(userIdClaim, out userId);
    }

    protected ObjectResult FailureProblem(string? detail, ResultErrorKind errorKind)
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
