using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Models;

/// <summary>
/// Temporal enrollment of a student in a <see cref="Models.CourseOffering"/>.
/// </summary>
public class Enrollment
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid CourseOfferingId { get; init; }
    public CourseOffering CourseOffering { get; init; } = null!;

    public Guid StudentUserId { get; init; }
    public User StudentUser { get; init; } = null!;

    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;

    public DateOnly EnrolledFrom { get; init; }
    public DateOnly? EnrolledTo { get; set; }
}
