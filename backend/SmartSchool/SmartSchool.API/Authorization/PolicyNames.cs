namespace SmartSchool.API.Authorization;

/// <summary>Authorization policy names used on controllers.</summary>
public static class PolicyNames
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string InstitutionAdmin = "InstitutionAdmin";
    public const string InstitutionManager = "InstitutionManager";
    public const string Teacher = "Teacher";
    public const string Student = "Student";
    public const string Parent = "Parent";
    public const string StudentOrParent = "StudentOrParent";
    public const string CourseInstructor = "CourseInstructor";
    public const string CourseLeadInstructor = "CourseLeadInstructor";
}
