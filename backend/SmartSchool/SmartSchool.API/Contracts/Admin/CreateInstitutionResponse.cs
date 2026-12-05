using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Admin;

public sealed record CreateInstitutionResponse(
    Guid InstitutionId,
    string Name,
    InstitutionStatus Status,
    Guid InitialAdminUserId);
