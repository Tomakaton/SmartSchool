using System.ComponentModel.DataAnnotations;
using SmartSchool.API.Models;

namespace SmartSchool.API.Contracts.Homerooms;

public sealed record UpdateHomeroomRequest(
    [param: Required, MaxLength(100)] string Name,
    long? RoomId = null,
    Guid? HomeroomTeacherId = null,
    [param: Range(Course.MinGradeLevel, Course.MaxGradeLevel)] int? GradeLevel = null);
