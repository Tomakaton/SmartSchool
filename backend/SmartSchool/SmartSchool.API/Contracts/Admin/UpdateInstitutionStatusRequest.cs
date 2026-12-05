using System.ComponentModel.DataAnnotations;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Admin;

public sealed record UpdateInstitutionStatusRequest(
    [param: Required] InstitutionStatus? Status);
