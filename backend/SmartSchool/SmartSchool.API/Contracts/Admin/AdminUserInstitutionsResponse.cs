namespace SmartSchool.API.Contracts.Admin;

public sealed record AdminUserInstitutionsResponse(
    Guid UserId,
    IReadOnlyList<AdminUserInstitutionAssignmentResponse> Assignments);

public sealed record AdminUserInstitutionAssignmentResponse(
    Guid InstitutionId,
    string InstitutionName,
    string Role,
    DateOnly ValidFrom,
    DateOnly? ValidTo);
