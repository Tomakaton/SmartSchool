using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Admin;

public sealed record AdminRegistrationRequestSummaryResponse(
    Guid Id,
    string InstitutionName,
    string InstitutionType,
    string ContactEmail,
    string ContactFirstName,
    string ContactLastName,
    InstitutionRegistrationRequestStatus Status,
    DateTime SubmittedAt);
