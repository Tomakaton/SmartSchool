using System.ComponentModel.DataAnnotations;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.People;

public sealed record UpdateInstitutionUserRequest(
    [param: Required, MaxLength(100)] string FirstName,
    [param: Required, MaxLength(100)] string LastName,
    [param: MaxLength(32)] string? PhoneNumber = null,
    DateOnly? DateOfBirth = null,
    Gender? Gender = null);
