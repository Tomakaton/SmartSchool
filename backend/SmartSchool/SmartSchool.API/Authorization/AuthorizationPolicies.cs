using Microsoft.AspNetCore.Authorization;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Authorization;

/// <summary>Registers all role-based authorization policies shared by the API and tests.</summary>
public static class AuthorizationPolicies
{
    public static AuthorizationBuilder AddSmartSchoolAuthorizationPolicies(this AuthorizationBuilder builder) =>
        builder
            .AddPolicy(PolicyNames.PlatformAdmin, policy =>
                policy.AddRequirements(new PlatformAdminRequirement()))
            .AddPolicy(PolicyNames.InstitutionAdmin, policy =>
                policy.AddRequirements(new InstitutionRoleRequirement(RoleNames.InstitutionAdmin)))
            .AddPolicy(PolicyNames.InstitutionManager, policy =>
                policy.AddRequirements(new InstitutionRoleRequirement(
                    RoleNames.InstitutionManager,
                    RoleNames.InstitutionAdmin)))
            .AddPolicy(PolicyNames.Teacher, policy =>
                policy.AddRequirements(new InstitutionRoleRequirement(RoleNames.Teacher)))
            .AddPolicy(PolicyNames.Student, policy =>
                policy.AddRequirements(new InstitutionRoleRequirement(RoleNames.Student)))
            .AddPolicy(PolicyNames.Parent, policy =>
                policy.AddRequirements(new InstitutionRoleRequirement(RoleNames.Parent)))
            .AddPolicy(PolicyNames.StudentOrParent, policy =>
                policy.AddRequirements(new InstitutionRoleRequirement(
                    RoleNames.Student,
                    RoleNames.Parent)))
            .AddPolicy(PolicyNames.CourseInstructor, policy =>
                policy.AddRequirements(new CourseInstructorRequirement(
                    InstructorRole.Primary,
                    InstructorRole.CoTeacher,
                    InstructorRole.TeacherAssistant,
                    InstructorRole.Substitute)))
            .AddPolicy(PolicyNames.CourseLeadInstructor, policy =>
                policy.AddRequirements(new CourseInstructorRequirement(
                    InstructorRole.Primary,
                    InstructorRole.CoTeacher,
                    InstructorRole.Substitute)));
}
