using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.People;
using SmartSchool.API.Services.People;

namespace SmartSchool.API.Controllers;

/// <summary>
/// Manages institutional user lookup, provisioning, profile updates, role removals,
/// invitations, directory listings, and student-parent links.
/// </summary>
[Route("api/institutions/{institutionId:guid}")]
[Authorize(Policy = PolicyNames.InstitutionManager)]
public class InstitutionUsersController(
    IInstitutionUserService institutionUserService,
    IStudentParentService studentParentService) : ApiControllerBase
{
    /// <summary>Checks whether a user already exists globally by email or government ID.</summary>
    [HttpGet("users/lookup")]
    public async Task<ActionResult<UserLookupResponse>> LookupUser(
        Guid institutionId,
        [FromQuery] string? identifier,
        CancellationToken cancellationToken)
    {
        var result = await institutionUserService.LookupUserAsync(institutionId, identifier, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Provisions a new user or links an existing global user to the institution.</summary>
    [HttpPost("users")]
    public async Task<ActionResult<ProvisionUserResponse>> ProvisionUser(
        Guid institutionId,
        ProvisionUserRequest request,
        CancellationToken cancellationToken)
    {
        var result = await institutionUserService.ProvisionUserAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Batch-provisions multiple users into the institution with partial-success reporting.</summary>
    [HttpPost("users/batch")]
    public async Task<ActionResult<BatchProvisionUsersResponse>> ProvisionUsersBatch(
        Guid institutionId,
        BatchProvisionUsersRequest request,
        CancellationToken cancellationToken)
    {
        var result = await institutionUserService.ProvisionUsersBatchAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Updates personal profile details for a user belonging to the institution.</summary>
    [HttpPut("users/{userId:guid}")]
    public async Task<ActionResult> UpdateUserProfile(
        Guid institutionId,
        Guid userId,
        UpdateInstitutionUserRequest request,
        CancellationToken cancellationToken)
    {
        var result = await institutionUserService.UpdateUserProfileAsync(
            institutionId,
            userId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Removes a specific tenant role from a user within this institution.</summary>
    [HttpDelete("users/{userId:guid}/roles/{role}")]
    public async Task<ActionResult> RemoveUserRole(
        Guid institutionId,
        Guid userId,
        string role,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var callerUserId))
        {
            return FailureProblem("Invalid access token.", ResultErrorKind.Unauthorized);
        }

        var result = await institutionUserService.RemoveUserRoleAsync(
            institutionId,
            callerUserId,
            userId,
            role,
            cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Returns a paginated list of active students in the institution.</summary>
    [HttpGet("students")]
    public async Task<ActionResult<PagedResponse<InstitutionStudentSummaryResponse>>> GetStudents(
        Guid institutionId,
        [FromQuery] int page = PaginationDefaults.DefaultPage,
        [FromQuery] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Ok(await institutionUserService.GetStudentsAsync(institutionId, page, limit, cancellationToken));

    /// <summary>Returns a paginated list of active teachers in the institution.</summary>
    [HttpGet("teachers")]
    public async Task<ActionResult<PagedResponse<InstitutionPersonSummaryResponse>>> GetTeachers(
        Guid institutionId,
        [FromQuery] int page = PaginationDefaults.DefaultPage,
        [FromQuery] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Ok(await institutionUserService.GetTeachersAsync(institutionId, page, limit, cancellationToken));

    /// <summary>Returns a paginated list of active parents in the institution.</summary>
    [HttpGet("parents")]
    public async Task<ActionResult<PagedResponse<InstitutionPersonSummaryResponse>>> GetParents(
        Guid institutionId,
        [FromQuery] int page = PaginationDefaults.DefaultPage,
        [FromQuery] int limit = PaginationDefaults.DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Ok(await institutionUserService.GetParentsAsync(institutionId, page, limit, cancellationToken));

    /// <summary>Generates and sends a magic-link invitation for an unactivated institution user.</summary>
    [HttpPost("users/{userId:guid}/magic-link")]
    public async Task<ActionResult> SendMagicLink(
        Guid institutionId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await institutionUserService.SendMagicLinkAsync(institutionId, userId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }

    /// <summary>Triggers batch magic-link invitations for multiple unactivated institution users.</summary>
    [HttpPost("users/batch-magic-link")]
    public async Task<ActionResult<BatchMagicLinkResponse>> SendBatchMagicLinks(
        Guid institutionId,
        BatchMagicLinkRequest request,
        CancellationToken cancellationToken)
    {
        var result = await institutionUserService.SendBatchMagicLinksAsync(institutionId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return Ok(result.Value);
    }

    /// <summary>Links a parent/guardian account to a student in the institution.</summary>
    [HttpPost("students/{studentId:guid}/parents")]
    public async Task<ActionResult<StudentParentLinkResponse>> LinkStudentParent(
        Guid institutionId,
        Guid studentId,
        LinkStudentParentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await studentParentService.LinkParentAsync(institutionId, studentId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Ends the active parent-student association.</summary>
    [HttpDelete("students/{studentId:guid}/parents/{parentId:guid}")]
    public async Task<ActionResult> UnlinkStudentParent(
        Guid institutionId,
        Guid studentId,
        Guid parentId,
        CancellationToken cancellationToken)
    {
        var result = await studentParentService.UnlinkParentAsync(institutionId, studentId, parentId, cancellationToken);

        if (!result.Succeeded)
        {
            return FailureProblem(result.Error, result.ErrorKind);
        }

        return NoContent();
    }
}
