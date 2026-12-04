using System.ComponentModel.DataAnnotations;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Institutions;

public sealed record SubmitInstitutionRegistrationRequest(
    [param: Required, MaxLength(200)] string InstitutionName,
    [param: Required, MaxLength(50)] string InstitutionType,
    [param: MaxLength(500)] string? Address,
    [param: Required, MaxLength(100)] string TimeZoneId,
    [param: Required, EmailAddress, MaxLength(256)] string ContactEmail,
    [param: Required, MaxLength(100)] string ContactFirstName,
    [param: Required, MaxLength(100)] string ContactLastName,
    [param: MaxLength(50)] string? GovernmentId = null,
    DateOnly? DateOfBirth = null,
    Gender? Gender = null,
    [param: MaxLength(32)] string? PhoneNumber = null);
