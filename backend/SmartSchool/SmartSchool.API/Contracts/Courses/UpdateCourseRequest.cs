using System.ComponentModel.DataAnnotations;
using SmartSchool.API.Models;

namespace SmartSchool.API.Contracts.Courses;

public sealed record UpdateCourseRequest(
    [param: Required, MaxLength(200)] string Name,
    [param: Range(1, int.MaxValue)] int DefaultUnits,
    [param: Range(Course.MinGradeLevel, Course.MaxGradeLevel)] int? GradeLevel = null,
    bool? IsActive = null);
