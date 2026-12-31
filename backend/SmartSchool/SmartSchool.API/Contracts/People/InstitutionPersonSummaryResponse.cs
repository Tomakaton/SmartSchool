namespace SmartSchool.API.Contracts.People;

public sealed record InstitutionPersonSummaryResponse(
    Guid Id,
    string FirstName,
    string LastName);
