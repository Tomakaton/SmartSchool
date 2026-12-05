using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Admin;

public sealed record AdminInstitutionSummaryResponse(
    Guid Id,
    string Name,
    string InstitutionType,
    InstitutionStatus Status,
    DateTime CreatedAt);
