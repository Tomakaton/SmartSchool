using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Models;

/// <summary>
/// Temporal assignment of a teacher to a <see cref="Models.CourseOffering"/>.
/// Null date bounds indicate the full parent term.
/// </summary>
public class CourseInstructor
{
    public long Id { get; init; }

    public Guid CourseOfferingId { get; init; }
    public CourseOffering CourseOffering { get; init; } = null!;

    public Guid InstructorUserId { get; init; }
    public User InstructorUser { get; init; } = null!;

    public InstructorRole InstructorRole { get; set; }

    public DateOnly? ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
}
