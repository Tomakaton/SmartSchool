using SmartSchool.Domain.Scheduling;

namespace SmartSchool.Tests.Domain;

[TestFixture]
public class ScheduleConflictDetectorTests
{
    private static readonly DateWindow FallTerm = new(new(2026, 9, 1), new(2027, 1, 31));
    private static readonly DateWindow SpringTerm = new(new(2027, 2, 1), new(2027, 6, 30));

    [Test]
    public void DetectForLessonTemplate_AdjacentTimesOrNonOverlappingTerms_ReturnsNoConflicts()
    {
        var offeringA = Guid.NewGuid();
        var offeringB = Guid.NewGuid();
        var teacherId = Guid.NewGuid();
        var studentId = Guid.NewGuid();

        var snapshot = new InstitutionScheduleSnapshot(
            [
                new ScheduledLessonSnapshot(1, offeringA, "Math A", 101, "101", new TimeSlot(1, new(8, 0), new(9, 30)), FallTerm),
                new ScheduledLessonSnapshot(2, offeringA, "Math A", 101, "101", new TimeSlot(2, new(8, 0), new(9, 30)), SpringTerm)
            ],
            [
                new OfferingInstructorSnapshot(10, offeringA, "Math A", teacherId, "Albert", FallTerm),
                new OfferingInstructorSnapshot(11, offeringB, "Physics A", teacherId, "Albert", FallTerm)
            ],
            [
                new OfferingEnrollmentSnapshot(offeringA, new HashSet<Guid> { studentId }),
                new OfferingEnrollmentSnapshot(offeringB, new HashSet<Guid> { studentId })
            ]);

        var adjacentSlot = ScheduleConflictDetector.DetectForLessonTemplate(
            new CandidateLessonSlot(offeringB, "Physics A", 101, "101", new TimeSlot(1, new(9, 30), new(11, 0)), FallTerm),
            snapshot);

        var differentTermSlot = ScheduleConflictDetector.DetectForLessonTemplate(
            new CandidateLessonSlot(offeringB, "Physics A", 101, "101", new TimeSlot(2, new(8, 0), new(9, 30)), FallTerm),
            snapshot);

        var selfUpdate = ScheduleConflictDetector.DetectForLessonTemplate(
            new CandidateLessonSlot(offeringA, "Math A", 101, "101", new TimeSlot(1, new(8, 0), new(9, 30)), FallTerm, ExcludedTemplateId: 1),
            snapshot);

        Assert.Multiple(() =>
        {
            Assert.That(adjacentSlot, Is.Empty);
            Assert.That(differentTermSlot, Is.Empty);
            Assert.That(selfUpdate, Is.Empty);
        });
    }

    [Test]
    public void DetectForLessonTemplate_ReturnsAllThreeConflictTypesWithoutShortCircuiting()
    {
        var offeringA = Guid.NewGuid();
        var offeringB = Guid.NewGuid();
        var teacherId = Guid.NewGuid();
        var student1 = Guid.NewGuid();
        var student2 = Guid.NewGuid();

        var snapshot = new InstitutionScheduleSnapshot(
            [
                new ScheduledLessonSnapshot(1, offeringA, "Physics 101", 101, "101", new TimeSlot(1, new(8, 0), new(9, 30)), FallTerm)
            ],
            [
                new OfferingInstructorSnapshot(10, offeringA, "Physics 101", teacherId, "Albert", FallTerm),
                new OfferingInstructorSnapshot(11, offeringB, "Math 101", teacherId, "Albert", FallTerm)
            ],
            [
                new OfferingEnrollmentSnapshot(offeringA, new HashSet<Guid> { student1, student2 }),
                new OfferingEnrollmentSnapshot(offeringB, new HashSet<Guid> { student1, student2 })
            ]);

        var conflicts = ScheduleConflictDetector.DetectForLessonTemplate(
            new CandidateLessonSlot(offeringB, "Math 101", 101, "101", new TimeSlot(1, new(8, 30), new(10, 0)), FallTerm),
            snapshot);

        Assert.Multiple(() =>
        {
            Assert.That(conflicts, Has.Count.EqualTo(3));
            Assert.That(conflicts.Select(c => c.Type), Is.EquivalentTo(new[]
            {
                ScheduleConflictType.RoomDoubleBooking,
                ScheduleConflictType.InstructorDoubleBooking,
                ScheduleConflictType.StudentDoubleBooking
            }));
            Assert.That(conflicts.Single(c => c.Type == ScheduleConflictType.StudentDoubleBooking).Message, Does.Contain("2 enrolled students"));
        });
    }

    [Test]
    public void DetectForInstructorAssignment_RespectsSubstituteDateWindows()
    {
        var offeringA = Guid.NewGuid();
        var offeringB = Guid.NewGuid();
        var subTeacherId = Guid.NewGuid();

        var snapshot = new InstitutionScheduleSnapshot(
            [
                new ScheduledLessonSnapshot(1, offeringA, "Math A", 101, "101", new TimeSlot(3, new(10, 0), new(11, 30)), FallTerm),
                new ScheduledLessonSnapshot(2, offeringB, "Physics A", 102, "102", new TimeSlot(3, new(10, 30), new(12, 0)), FallTerm)
            ],
            [
                new OfferingInstructorSnapshot(10, offeringA, "Math A", subTeacherId, "Sub Teacher", new DateWindow(new(2026, 11, 1), new(2026, 11, 10)))
            ],
            []);

        var nonOverlappingSub = ScheduleConflictDetector.DetectForInstructorAssignment(
            new CandidateInstructorAssignment(offeringB, "Physics A", subTeacherId, "Sub Teacher", new DateWindow(new(2026, 11, 11), new(2026, 11, 20))),
            snapshot);

        var overlappingSub = ScheduleConflictDetector.DetectForInstructorAssignment(
            new CandidateInstructorAssignment(offeringB, "Physics A", subTeacherId, "Sub Teacher", new DateWindow(new(2026, 11, 5), new(2026, 11, 15))),
            snapshot);

        Assert.Multiple(() =>
        {
            Assert.That(nonOverlappingSub, Is.Empty);
            Assert.That(overlappingSub, Has.Count.EqualTo(1));
            Assert.That(overlappingSub[0].Type, Is.EqualTo(ScheduleConflictType.InstructorDoubleBooking));
        });
    }
}
