using System.ComponentModel.DataAnnotations;
using SmartSchool.API.Models;

namespace SmartSchool.API.Contracts.Courses;

public sealed record CreateCourseRequest(
    [param: Required, MaxLength(200)] string Name,
    [param: Range(Course.MinGradeLevel, Course.MaxGradeLevel)] int GradeLevel,
    [param: Range(1, int.MaxValue)] int DefaultUnits);

public sealed record CourseResponse(
    Guid Id,
    string Name,
    int GradeLevel,
    int DefaultUnits);
