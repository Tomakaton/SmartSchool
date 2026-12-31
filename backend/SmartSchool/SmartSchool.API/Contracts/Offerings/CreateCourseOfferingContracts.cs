using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Offerings;

public sealed record CreateCourseOfferingRequest(
    [property: JsonRequired] Guid CourseId,
    [param: Range(1, long.MaxValue)] long TermId,
    [param: Required, MaxLength(200)] string Name,
    [param: Range(Course.MinGradeLevel, Course.MaxGradeLevel)] int GradeLevel,
    [param: Range(1, int.MaxValue)] int Units);

public sealed record CourseOfferingInstructorSummaryResponse(
    long AssignmentId,
    Guid InstructorUserId,
    InstructorRole InstructorRole,
    DateOnly? ValidFrom,
    DateOnly? ValidTo);

public sealed record CourseOfferingResponse(
    Guid Id,
    Guid CourseId,
    long TermId,
    string Name,
    int GradeLevel,
    int Units,
    IReadOnlyList<CourseOfferingInstructorSummaryResponse> Instructors);
