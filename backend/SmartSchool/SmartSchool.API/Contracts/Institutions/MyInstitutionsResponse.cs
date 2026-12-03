namespace SmartSchool.API.Contracts.Institutions;

public sealed record MyInstitutionsResponse(
    Guid UserId,
    IReadOnlyList<MyInstitutionMembership> Institutions);

public sealed record MyInstitutionMembership(
    Guid InstitutionId,
    string InstitutionName,
    string Role,
    DateOnly ValidFrom,
    DateOnly? ValidTo);
