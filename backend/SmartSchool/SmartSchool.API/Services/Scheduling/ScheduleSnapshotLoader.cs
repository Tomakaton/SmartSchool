using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Data;
using SmartSchool.API.Models.Enums;
using SmartSchool.Domain.Scheduling;

namespace SmartSchool.API.Services.Scheduling;

/// <inheritdoc />
public sealed class ScheduleSnapshotLoader(ApplicationDbContext dbContext) : IScheduleSnapshotLoader
{
    /// <inheritdoc />
    public async Task<InstitutionScheduleSnapshot> LoadAsync(
        Guid institutionId,
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var lessonRows = await dbContext.LessonTemplates
            .AsNoTracking()
            .Where(template =>
                template.IsActive
                && template.CourseOffering.InstitutionId == institutionId)
            .Select(template => new
            {
                template.Id,
                template.CourseOfferingId,
                OfferingName = template.CourseOffering.Name,
                template.RoomId,
                template.Room.RoomNumber,
                template.DayOfWeek,
                template.StartTime,
                template.EndTime,
                template.CourseOffering.Term.StartDate,
                template.CourseOffering.Term.EndDate
            })
            .ToListAsync(cancellationToken);

        var lessons = lessonRows
            .Select(row => new ScheduledLessonSnapshot(
                row.Id,
                row.CourseOfferingId,
                row.OfferingName,
                row.RoomId,
                row.RoomNumber,
                new TimeSlot(row.DayOfWeek, row.StartTime, row.EndTime),
                new DateWindow(row.StartDate, row.EndDate)))
            .ToList();

        var instructorRows = await dbContext.CourseInstructors
            .AsNoTracking()
            .Where(assignment =>
                assignment.CourseOffering.InstitutionId == institutionId
                && (assignment.ValidTo == null || assignment.ValidTo >= today))
            .Select(assignment => new
            {
                assignment.Id,
                assignment.CourseOfferingId,
                OfferingName = assignment.CourseOffering.Name,
                assignment.InstructorUserId,
                FirstName = assignment.InstructorUser.UserInfo != null ? assignment.InstructorUser.UserInfo.FirstName : null,
                LastName = assignment.InstructorUser.UserInfo != null ? assignment.InstructorUser.UserInfo.LastName : null,
                assignment.InstructorUser.Email,
                assignment.ValidFrom,
                assignment.ValidTo,
                TermStart = assignment.CourseOffering.Term.StartDate,
                TermEnd = assignment.CourseOffering.Term.EndDate
            })
            .ToListAsync(cancellationToken);

        var instructors = new List<OfferingInstructorSnapshot>(instructorRows.Count);
        foreach (var row in instructorRows)
        {
            var effectiveStart = row.ValidFrom is { } from && from > row.TermStart ? from : row.TermStart;
            var effectiveEnd = row.ValidTo is { } to && to < row.TermEnd ? to : row.TermEnd;
            if (effectiveEnd < effectiveStart)
            {
                continue;
            }

            var displayName = !string.IsNullOrWhiteSpace(row.FirstName) || !string.IsNullOrWhiteSpace(row.LastName)
                ? $"{row.FirstName} {row.LastName}".Trim()
                : row.Email;

            instructors.Add(new OfferingInstructorSnapshot(
                row.Id,
                row.CourseOfferingId,
                row.OfferingName,
                row.InstructorUserId,
                displayName,
                new DateWindow(effectiveStart, effectiveEnd)));
        }

        var enrollmentRows = await dbContext.Enrollments
            .AsNoTracking()
            .Where(enrollment =>
                enrollment.CourseOffering.InstitutionId == institutionId
                && enrollment.Status == EnrollmentStatus.Active
                && enrollment.EnrolledFrom <= today
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today))
            .Select(enrollment => new { enrollment.CourseOfferingId, enrollment.StudentUserId })
            .ToListAsync(cancellationToken);

        var enrollments = enrollmentRows
            .GroupBy(row => row.CourseOfferingId)
            .Select(group => new OfferingEnrollmentSnapshot(
                group.Key,
                group.Select(row => row.StudentUserId).ToHashSet()))
            .ToList();

        return new InstitutionScheduleSnapshot(lessons, instructors, enrollments);
    }
}
