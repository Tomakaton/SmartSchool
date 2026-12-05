using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Institutions;

public sealed record InstitutionProfileResponse(
    Guid Id,
    string Name,
    string InstitutionType,
    string? Address,
    InstitutionStatus Status,
    string TimeZoneId,
    DateTime CreatedAt);
