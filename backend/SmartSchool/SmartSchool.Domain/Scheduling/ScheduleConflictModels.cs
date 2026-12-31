namespace SmartSchool.Domain.Scheduling;

public enum ScheduleConflictType
{
    RoomDoubleBooking,
    InstructorDoubleBooking,
    StudentDoubleBooking
}

public sealed record ScheduleConflict(
    ScheduleConflictType Type,
    string Message);

public readonly record struct DateWindow(DateOnly Start, DateOnly End)
{
    public bool Overlaps(DateWindow other) =>
        Start <= other.End && other.Start <= End;

    public DateWindow? Intersect(DateWindow other)
    {
        var start = Start > other.Start ? Start : other.Start;
        var end = End < other.End ? End : other.End;
        return start <= end ? new DateWindow(start, end) : null;
    }
}

public readonly record struct TimeSlot(int DayOfWeek, TimeOnly StartTime, TimeOnly EndTime)
{
    public bool Overlaps(TimeSlot other) =>
        DayOfWeek == other.DayOfWeek
        && StartTime < other.EndTime
        && other.StartTime < EndTime;
}

public sealed record ScheduledLessonSnapshot(
    long TemplateId,
    Guid OfferingId,
    string OfferingName,
    long RoomId,
    string RoomLabel,
    TimeSlot Slot,
    DateWindow TermWindow);

public sealed record OfferingInstructorSnapshot(
    long AssignmentId,
    Guid OfferingId,
    string OfferingName,
    Guid InstructorUserId,
    string InstructorDisplayName,
    DateWindow EffectiveWindow);

public sealed record OfferingEnrollmentSnapshot(
    Guid OfferingId,
    IReadOnlySet<Guid> StudentIds);

public sealed record InstitutionScheduleSnapshot(
    IReadOnlyList<ScheduledLessonSnapshot> Lessons,
    IReadOnlyList<OfferingInstructorSnapshot> Instructors,
    IReadOnlyList<OfferingEnrollmentSnapshot> Enrollments);

public sealed record CandidateLessonSlot(
    Guid OfferingId,
    string OfferingName,
    long RoomId,
    string RoomLabel,
    TimeSlot Slot,
    DateWindow TermWindow,
    long? ExcludedTemplateId = null);

public sealed record CandidateInstructorAssignment(
    Guid OfferingId,
    string OfferingName,
    Guid InstructorUserId,
    string InstructorDisplayName,
    DateWindow EffectiveWindow,
    long? ExcludedAssignmentId = null);
