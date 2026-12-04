using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Institutions;

public sealed record InstitutionRegistrationRequestResponse(
    Guid Id,
    string InstitutionName,
    string InstitutionType,
    string? Address,
    string TimeZoneId,
    string ContactEmail,
    string ContactFirstName,
    string ContactLastName,
    InstitutionRegistrationRequestStatus Status,
    DateTime SubmittedAt);
