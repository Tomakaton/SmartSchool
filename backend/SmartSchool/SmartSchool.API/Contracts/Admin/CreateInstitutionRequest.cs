using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Admin;

public sealed record CreateInstitutionRequest(
    [param: Required, MaxLength(200)] string Name,
    [param: Required, MaxLength(50)] string InstitutionType,
    [param: MaxLength(500)] string? Address,
    [param: Required, MaxLength(100)] string TimeZoneId,
    [param: Required, EmailAddress, MaxLength(256)] string AdminEmail,
    [param: Required, MaxLength(100)] string AdminFirstName,
    [param: Required, MaxLength(100)] string AdminLastName);
