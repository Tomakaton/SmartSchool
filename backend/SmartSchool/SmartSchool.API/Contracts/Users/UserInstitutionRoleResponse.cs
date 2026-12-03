namespace SmartSchool.API.Contracts.Users;

public sealed record UserInstitutionRoleResponse(
    string Role,
    string InstitutionName,
    Guid InstitutionId);
