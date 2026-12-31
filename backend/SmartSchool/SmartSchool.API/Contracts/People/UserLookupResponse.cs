namespace SmartSchool.API.Contracts.People;

public sealed record UserLookupResponse(
    bool Exists,
    Guid? UserId = null,
    string? FirstName = null,
    string? LastName = null,
    string? Email = null);
