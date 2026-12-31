namespace SmartSchool.API.Models;

/// <summary>
/// Administrative homeroom class within an academic year, optionally tied to a physical room
/// and a homeroom educator (teacher).
/// </summary>
public class Homeroom
{
    public long Id { get; init; }

    public long AcademicYearId { get; init; }
    public AcademicYear AcademicYear { get; init; } = null!;

    public required string Name { get; set; }
    public int GradeLevel { get; set; }

    public long? RoomId { get; set; }
    public Room? Room { get; set; }

    public Guid? EducatorUserId { get; set; }
    public User? EducatorUser { get; set; }

    public ICollection<HomeroomAssignment> Assignments { get; init; } = [];
}
