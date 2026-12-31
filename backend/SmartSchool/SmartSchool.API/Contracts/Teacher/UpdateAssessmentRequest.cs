using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Teacher;

public sealed record UpdateAssessmentRequest(
    [param: Required, MaxLength(200)] string Name,
    [property: JsonRequired] AssessmentType Type,
    [param: Range(Assessment.MinWeight, Assessment.MaxWeight)] int Weight,
    [param: Range(1, int.MaxValue)] int MaxScore,
    bool? IsExternal = null);
