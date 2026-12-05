using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Admin;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Platform-admin surface for tenant lifecycle, onboarding request review, and cross-tenant
/// identity administration.
/// </summary>
[Route("api/[controller]")]
[Authorize(Policy = PolicyNames.PlatformAdmin)]
public class AdminController(
    IAdminInstitutionService adminInstitutionService,
    IAdminUserService adminUserService) : ApiControllerBase
{
    /// <summary>Returns a paginated list of institutions, optionally filtered by status.</summary>
    [HttpGet("institutions")]
    public async Task<ActionResult<PagedResponse<AdminInstitutionSummaryResponse>>> GetInstitutions(
        [FromQuery] InstitutionStatus? status = null,
        [FromQuery, Range(PaginationDefaults.DefaultPage, int.MaxValue)] int page = PaginationDefaults.DefaultPage,
        [FromQuery, Range(1, PaginationDefaults.MaxLimit)] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        var response = await adminInstitutionService.GetInstitutionsAsync(status, page, limit, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Provisions a new <c>ACTIVE</c> institution and assigns or creates its initial
    /// <c>INSTITUTION_ADMIN</c>.
    /// </summary>
    [HttpPost("institutions")]
    public async Task<ActionResult<CreateInstitutionResponse>> CreateInstitution(
        CreateInstitutionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await adminInstitutionService.CreateInstitutionAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>
    /// Returns a paginated list of school registration requests, optionally filtered by status.
    /// </summary>
    [HttpGet("institutions/requests")]
    public async Task<ActionResult<PagedResponse<AdminRegistrationRequestSummaryResponse>>> GetRegistrationRequests(
        [FromQuery] InstitutionRegistrationRequestStatus? status = null,
        [FromQuery, Range(PaginationDefaults.DefaultPage, int.MaxValue)] int page = PaginationDefaults.DefaultPage,
        [FromQuery, Range(1, PaginationDefaults.MaxLimit)] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        var response = await adminInstitutionService.GetRegistrationRequestsAsync(
            status,
            page,
            limit,
            cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Approves or rejects a pending school registration request. Approval atomically provisions
    /// the institution and its initial administrator.
    /// </summary>
    [HttpPut("institutions/requests/{requestId:guid}")]
    public async Task<ActionResult> ReviewRegistrationRequest(
        Guid requestId,
        ReviewInstitutionRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var reviewerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await adminInstitutionService.ReviewRegistrationRequestAsync(
            requestId,
            reviewerUserId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>
    /// Updates an institution's operational status (<c>ACTIVE</c>, <c>SUSPENDED</c>,
    /// <c>ARCHIVED</c>) and evicts its authorization cache entries immediately.
    /// </summary>
    [HttpPut("institutions/{institutionId:guid}/status")]
    public async Task<ActionResult> UpdateInstitutionStatus(
        Guid institutionId,
        UpdateInstitutionStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await adminInstitutionService.UpdateInstitutionStatusAsync(
            institutionId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>
    /// Searches the global user registry across email, first name, last name, and government ID.
    /// </summary>
    [HttpGet("users")]
    public async Task<ActionResult<PagedResponse<AdminUserSummaryResponse>>> GetUsers(
        [FromQuery] string? query = null,
        [FromQuery, Range(PaginationDefaults.DefaultPage, int.MaxValue)] int page = PaginationDefaults.DefaultPage,
        [FromQuery, Range(1, PaginationDefaults.MaxLimit)] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        var response = await adminUserService.GetUsersAsync(query, page, limit, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Lists every institution assignment (including historical and inactive) for a global user.
    /// </summary>
    [HttpGet("users/{userId:guid}/institutions")]
    public async Task<ActionResult<AdminUserInstitutionsResponse>> GetUserInstitutions(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await adminUserService.GetUserInstitutionsAsync(userId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Grants or revokes global <c>PLATFORM_ADMIN</c> privileges for a user, rotating their
    /// security stamp and evicting cached platform roles immediately.
    /// </summary>
    [HttpPut("users/{userId:guid}/platform-role")]
    public async Task<ActionResult> UpdatePlatformRole(
        Guid userId,
        UpdatePlatformRoleRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await adminUserService.UpdatePlatformRoleAsync(
            callerUserId,
            userId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
