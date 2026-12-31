using Microsoft.AspNetCore.Authorization;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Authorization;

/// <summary>
/// Requires the caller to be the addressed teacher (<c>{teacherId} == sub</c>), hold an active
/// <c>TEACHER</c> role in <c>{institutionId}</c>, and hold an active <see cref="Models.CourseInstructor"/>
/// assignment on <c>{offeringId}</c> with one of <see cref="AllowedRoles"/>.
/// </summary>
public sealed class CourseInstructorRequirement(params InstructorRole[] allowedRoles) : IAuthorizationRequirement
{
    public IReadOnlySet<InstructorRole> AllowedRoles { get; } = new HashSet<InstructorRole>(allowedRoles);
}
