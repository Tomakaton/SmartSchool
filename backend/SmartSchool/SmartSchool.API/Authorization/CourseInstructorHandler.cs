using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Authorization;

/// <summary>
/// Authorizes teacher-scoped offering routes by verifying <c>{teacherId} == sub</c>, an active
/// <c>TEACHER</c> role in <c>{institutionId}</c>, and an active <see cref="CourseInstructor"/>
/// assignment matching the required instructor role set.
/// </summary>
public sealed class CourseInstructorHandler(
    ApplicationDbContext dbContext,
    IRoleResolutionService roleResolutionService,
    TimeProvider timeProvider) : AuthorizationHandler<CourseInstructorRequirement>
{
    private const string InstitutionIdRouteKey = "institutionId";
    private const string TeacherIdRouteKey = "teacherId";
    private const string OfferingIdRouteKey = "offeringId";

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        CourseInstructorRequirement requirement)
    {
        if (context.Resource is not HttpContext httpContext)
        {
            return;
        }

        if (!Guid.TryParse(context.User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
        {
            return;
        }

        if (!Guid.TryParse(httpContext.GetRouteValue(InstitutionIdRouteKey)?.ToString(), out var institutionId)
            || !Guid.TryParse(httpContext.GetRouteValue(TeacherIdRouteKey)?.ToString(), out var teacherId)
            || !Guid.TryParse(httpContext.GetRouteValue(OfferingIdRouteKey)?.ToString(), out var offeringId))
        {
            return;
        }

        if (teacherId != userId)
        {
            return;
        }

        var cancellationToken = httpContext.RequestAborted;
        var activeRoles = await roleResolutionService.GetActiveInstitutionRolesAsync(
            userId,
            institutionId,
            cancellationToken);

        if (!activeRoles.Contains(RoleNames.Teacher))
        {
            return;
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, timeProvider, cancellationToken);
        if (today is null)
        {
            return;
        }

        var assignedRoles = await dbContext.CourseInstructors
            .AsNoTracking()
            .Where(assignment =>
                assignment.CourseOfferingId == offeringId
                && assignment.CourseOffering.InstitutionId == institutionId
                && assignment.InstructorUserId == userId
                && (assignment.ValidFrom == null || assignment.ValidFrom <= today.Value)
                && (assignment.ValidTo == null || assignment.ValidTo >= today.Value))
            .Select(assignment => assignment.InstructorRole)
            .ToListAsync(cancellationToken);

        if (assignedRoles.Any(requirement.AllowedRoles.Contains))
        {
            context.Succeed(requirement);
        }
    }
}
