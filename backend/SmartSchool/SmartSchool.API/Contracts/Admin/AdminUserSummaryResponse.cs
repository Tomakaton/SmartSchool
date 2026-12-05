namespace SmartSchool.API.Contracts.Admin;

public sealed record AdminUserSummaryResponse(
    Guid UserId,
    string Email,
    string? FirstName,
    string? LastName,
    bool IsActivated,
    DateTime CreatedAt);
