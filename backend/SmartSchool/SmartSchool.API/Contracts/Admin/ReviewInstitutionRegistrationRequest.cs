using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Admin;

public sealed record ReviewInstitutionRegistrationRequest(
    [param: Required] RegistrationRequestDecision? Decision,
    [param: MaxLength(500)] string? RejectionReason = null);
