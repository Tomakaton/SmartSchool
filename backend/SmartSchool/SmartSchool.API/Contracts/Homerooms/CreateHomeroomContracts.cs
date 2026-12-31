using System.ComponentModel.DataAnnotations;
using SmartSchool.API.Models;

namespace SmartSchool.API.Contracts.Homerooms;

public sealed record CreateHomeroomRequest(
    [param: Required, MaxLength(100)] string Name,
    [param: Range(Course.MinGradeLevel, Course.MaxGradeLevel)] int GradeLevel,
    [param: Range(1, long.MaxValue)] long AcademicYearId,
    long? RoomId = null,
    Guid? HomeroomTeacherId = null);

public sealed record HomeroomResponse(
    long Id,
    string Name,
    int GradeLevel,
    long AcademicYearId,
    long? RoomId,
    Guid? HomeroomTeacherId);
