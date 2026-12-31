namespace SmartSchool.Domain.Scheduling;

/// <summary>
/// Pure, deterministic schedule conflict detector that evaluates room, instructor, and student
/// double-bookings without short-circuiting so callers receive every detected conflict.
/// </summary>
public static class ScheduleConflictDetector
{
    public static IReadOnlyList<ScheduleConflict> DetectForLessonTemplate(
        CandidateLessonSlot candidate,
        InstitutionScheduleSnapshot snapshot)
    {
        var conflicts = new List<ScheduleConflict>();

        var overlappingLessons = snapshot.Lessons
            .Where(lesson =>
                lesson.TemplateId != candidate.ExcludedTemplateId
                && lesson.Slot.Overlaps(candidate.Slot)
                && lesson.TermWindow.Overlaps(candidate.TermWindow))
            .ToList();

        DetectRoomConflicts(candidate, overlappingLessons, conflicts);
        DetectInstructorConflictsForLesson(candidate, overlappingLessons, snapshot.Instructors, conflicts);
        DetectStudentConflictsForLesson(candidate, overlappingLessons, snapshot.Enrollments, conflicts);

        return conflicts;
    }

    public static IReadOnlyList<ScheduleConflict> DetectForInstructorAssignment(
        CandidateInstructorAssignment candidate,
        InstitutionScheduleSnapshot snapshot)
    {
        var conflicts = new List<ScheduleConflict>();

        var candidateOfferingLessons = snapshot.Lessons
            .Where(lesson => lesson.OfferingId == candidate.OfferingId)
            .ToList();

        if (candidateOfferingLessons.Count == 0)
        {
            return conflicts;
        }

        var otherInstructorAssignments = snapshot.Instructors
            .Where(assignment =>
                assignment.InstructorUserId == candidate.InstructorUserId
                && assignment.AssignmentId != candidate.ExcludedAssignmentId
                && assignment.OfferingId != candidate.OfferingId
                && assignment.EffectiveWindow.Overlaps(candidate.EffectiveWindow))
            .ToList();

        if (otherInstructorAssignments.Count == 0)
        {
            return conflicts;
        }

        var reportedOfferings = new HashSet<Guid>();

        foreach (var otherAssignment in otherInstructorAssignments)
        {
            if (reportedOfferings.Contains(otherAssignment.OfferingId))
            {
                continue;
            }

            var otherLessons = snapshot.Lessons.Where(lesson => lesson.OfferingId == otherAssignment.OfferingId);
            var hasTimeOverlap = candidateOfferingLessons.Any(candidateLesson =>
                otherLessons.Any(otherLesson => candidateLesson.Slot.Overlaps(otherLesson.Slot)));

            if (hasTimeOverlap)
            {
                reportedOfferings.Add(otherAssignment.OfferingId);
                conflicts.Add(new ScheduleConflict(
                    ScheduleConflictType.InstructorDoubleBooking,
                    $"{candidate.InstructorDisplayName} is already teaching {otherAssignment.OfferingName} during overlapping dates and lesson times."));
            }
        }

        return conflicts;
    }

    private static void DetectRoomConflicts(
        CandidateLessonSlot candidate,
        IReadOnlyList<ScheduledLessonSnapshot> overlappingLessons,
        List<ScheduleConflict> conflicts)
    {
        var hasRoomCollision = overlappingLessons.Any(lesson => lesson.RoomId == candidate.RoomId);
        if (hasRoomCollision)
        {
            conflicts.Add(new ScheduleConflict(
                ScheduleConflictType.RoomDoubleBooking,
                $"Room {candidate.RoomLabel} is already booked at this time."));
        }
    }

    private static void DetectInstructorConflictsForLesson(
        CandidateLessonSlot candidate,
        IReadOnlyList<ScheduledLessonSnapshot> overlappingLessons,
        IReadOnlyList<OfferingInstructorSnapshot> allInstructors,
        List<ScheduleConflict> conflicts)
    {
        var candidateInstructors = allInstructors
            .Where(assignment => assignment.OfferingId == candidate.OfferingId)
            .ToList();

        if (candidateInstructors.Count == 0)
        {
            return;
        }

        var overlappingOfferingIds = overlappingLessons
            .Select(lesson => lesson.OfferingId)
            .Where(offeringId => offeringId != candidate.OfferingId)
            .ToHashSet();

        if (overlappingOfferingIds.Count == 0)
        {
            return;
        }

        var reportedPairs = new HashSet<(Guid InstructorUserId, Guid OtherOfferingId)>();

        foreach (var candidateInstructor in candidateInstructors)
        {
            var candidateWindow = candidateInstructor.EffectiveWindow.Intersect(candidate.TermWindow);
            if (candidateWindow is null)
            {
                continue;
            }

            foreach (var otherAssignment in allInstructors)
            {
                if (otherAssignment.InstructorUserId != candidateInstructor.InstructorUserId
                    || !overlappingOfferingIds.Contains(otherAssignment.OfferingId)
                    || !otherAssignment.EffectiveWindow.Overlaps(candidateWindow.Value))
                {
                    continue;
                }

                if (reportedPairs.Add((candidateInstructor.InstructorUserId, otherAssignment.OfferingId)))
                {
                    conflicts.Add(new ScheduleConflict(
                        ScheduleConflictType.InstructorDoubleBooking,
                        $"{candidateInstructor.InstructorDisplayName} is already teaching {otherAssignment.OfferingName} at this time."));
                }
            }
        }
    }

    private static void DetectStudentConflictsForLesson(
        CandidateLessonSlot candidate,
        IReadOnlyList<ScheduledLessonSnapshot> overlappingLessons,
        IReadOnlyList<OfferingEnrollmentSnapshot> allEnrollments,
        List<ScheduleConflict> conflicts)
    {
        var candidateStudents = allEnrollments
            .FirstOrDefault(enrollment => enrollment.OfferingId == candidate.OfferingId)
            ?.StudentIds;

        if (candidateStudents is null || candidateStudents.Count == 0)
        {
            return;
        }

        var overlappingOfferingIds = overlappingLessons
            .Select(lesson => lesson.OfferingId)
            .Where(offeringId => offeringId != candidate.OfferingId)
            .ToHashSet();

        if (overlappingOfferingIds.Count == 0)
        {
            return;
        }

        var affectedStudents = new HashSet<Guid>();
        foreach (var otherEnrollment in allEnrollments.Where(e => overlappingOfferingIds.Contains(e.OfferingId)))
        {
            foreach (var studentId in candidateStudents)
            {
                if (otherEnrollment.StudentIds.Contains(studentId))
                {
                    affectedStudents.Add(studentId);
                }
            }
        }

        if (affectedStudents.Count > 0)
        {
            var noun = affectedStudents.Count == 1 ? "enrolled student has" : "enrolled students have";
            conflicts.Add(new ScheduleConflict(
                ScheduleConflictType.StudentDoubleBooking,
                $"{affectedStudents.Count} {noun} another lesson at this time."));
        }
    }
}
