using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Teacher;

/// <inheritdoc />
public sealed class TeacherAttendanceService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : ITeacherAttendanceService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<TeacherLessonTemplateResponse>>> GetLessonTemplatesAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        if (!await OfferingExistsAsync(institutionId, offeringId, cancellationToken))
        {
            return Result<IReadOnlyList<TeacherLessonTemplateResponse>>.Failure(
                "Course offering was not found.",
                ResultErrorKind.NotFound);
        }

        IReadOnlyList<TeacherLessonTemplateResponse> templates = await dbContext.LessonTemplates
            .AsNoTracking()
            .Where(template => template.CourseOfferingId == offeringId && template.IsActive)
            .OrderBy(template => template.DayOfWeek)
            .ThenBy(template => template.StartTime)
            .ThenBy(template => template.Id)
            .Select(template => new TeacherLessonTemplateResponse(
                template.Id,
                template.DayOfWeek,
                template.StartTime,
                template.EndTime,
                template.RoomId))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<TeacherLessonTemplateResponse>>.Success(templates);
    }

    /// <inheritdoc />
    public async Task<Result<EnsureLessonResponse>> EnsureLessonAsync(
        Guid institutionId,
        Guid offeringId,
        EnsureLessonRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.DayOfTheWeek is < LessonTemplate.MinDayOfWeek or > LessonTemplate.MaxDayOfWeek)
        {
            return Result<EnsureLessonResponse>.Failure(
                "Day of week must be between 1 (Monday) and 7 (Sunday).",
                ResultErrorKind.Validation);
        }

        if (request.EndTime <= request.StartTime)
        {
            return Result<EnsureLessonResponse>.Failure(
                "End time must be after start time.",
                ResultErrorKind.Validation);
        }

        if (!await OfferingExistsAsync(institutionId, offeringId, cancellationToken))
        {
            return Result<EnsureLessonResponse>.Failure(
                "Course offering was not found.",
                ResultErrorKind.NotFound);
        }

        var template = await dbContext.LessonTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.CourseOfferingId == offeringId
                    && item.IsActive
                    && item.DayOfWeek == request.DayOfTheWeek
                    && item.StartTime == request.StartTime
                    && item.EndTime == request.EndTime,
                cancellationToken);

        if (template is null)
        {
            return Result<EnsureLessonResponse>.Failure(
                "Supplied day and time do not match an active lesson template for this course offering.",
                ResultErrorKind.Conflict);
        }

        var existingLesson = await dbContext.Lessons
            .AsNoTracking()
            .FirstOrDefaultAsync(
                lesson => lesson.LessonTemplateId == template.Id && lesson.Date == request.Date,
                cancellationToken);

        if (existingLesson is not null)
        {
            return Result<EnsureLessonResponse>.Success(ToEnsureResponse(existingLesson, template));
        }

        var newLesson = new Lesson
        {
            LessonTemplateId = template.Id,
            Date = request.Date
        };
        dbContext.Lessons.Add(newLesson);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result<EnsureLessonResponse>.Success(ToEnsureResponse(newLesson, template));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            dbContext.ChangeTracker.Clear();
            var concurrentLesson = await dbContext.Lessons
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    lesson => lesson.LessonTemplateId == template.Id && lesson.Date == request.Date,
                    cancellationToken);

            return concurrentLesson is not null
                ? Result<EnsureLessonResponse>.Success(ToEnsureResponse(concurrentLesson, template))
                : Result<EnsureLessonResponse>.Failure("Failed to ensure lesson.", ResultErrorKind.Conflict);
        }
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<TeacherLessonEventResponse>>> GetLessonEventsAsync(
        Guid institutionId,
        Guid offeringId,
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        if (!await LessonExistsAsync(institutionId, offeringId, lessonId, cancellationToken))
        {
            return Result<IReadOnlyList<TeacherLessonEventResponse>>.Failure(
                "Lesson was not found.",
                ResultErrorKind.NotFound);
        }

        IReadOnlyList<TeacherLessonEventResponse> events = await dbContext.LessonEvents
            .AsNoTracking()
            .Where(lessonEvent => lessonEvent.LessonId == lessonId)
            .OrderBy(lessonEvent => lessonEvent.User.UserInfo != null ? lessonEvent.User.UserInfo.LastName : string.Empty)
            .ThenBy(lessonEvent => lessonEvent.User.UserInfo != null ? lessonEvent.User.UserInfo.FirstName : string.Empty)
            .ThenBy(lessonEvent => lessonEvent.Id)
            .Select(lessonEvent => new TeacherLessonEventResponse(
                lessonEvent.Id,
                lessonEvent.UserId,
                lessonEvent.User.UserInfo != null ? lessonEvent.User.UserInfo.FirstName : string.Empty,
                lessonEvent.User.UserInfo != null ? lessonEvent.User.UserInfo.LastName : string.Empty,
                lessonEvent.Type,
                lessonEvent.IsJustified))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<TeacherLessonEventResponse>>.Success(events);
    }

    /// <inheritdoc />
    public async Task<Result> UpsertLessonEventsAsync(
        Guid institutionId,
        Guid offeringId,
        Guid lessonId,
        UpsertLessonEventsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Events is null || request.Events.Count == 0)
        {
            return Result.Failure("At least one lesson event must be provided.", ResultErrorKind.Validation);
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        if (!await LessonExistsAsync(institutionId, offeringId, lessonId, cancellationToken))
        {
            return Result.Failure("Lesson was not found.", ResultErrorKind.NotFound);
        }

        var eventsByStudentId = new Dictionary<Guid, LessonEventType>();
        foreach (var item in request.Events)
        {
            eventsByStudentId[item.StudentId] = item.Type;
        }

        var requestedStudentIds = eventsByStudentId.Keys.ToList();
        var enrolledStudentIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(enrollment =>
                enrollment.CourseOfferingId == offeringId
                && requestedStudentIds.Contains(enrollment.StudentUserId)
                && enrollment.Status == EnrollmentStatus.Active
                && enrollment.EnrolledFrom <= today.Value
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value))
            .Select(enrollment => enrollment.StudentUserId)
            .ToListAsync(cancellationToken);

        var enrolledSet = enrolledStudentIds.ToHashSet();
        if (requestedStudentIds.Any(studentId => !enrolledSet.Contains(studentId)))
        {
            return Result.Failure(
                "One or more students are not actively enrolled in this course offering.",
                ResultErrorKind.Validation);
        }

        var existingEvents = await dbContext.LessonEvents
            .Where(lessonEvent => lessonEvent.LessonId == lessonId && requestedStudentIds.Contains(lessonEvent.UserId))
            .ToDictionaryAsync(lessonEvent => lessonEvent.UserId, cancellationToken);

        foreach (var (studentId, eventType) in eventsByStudentId)
        {
            if (existingEvents.TryGetValue(studentId, out var existing))
            {
                existing.Type = eventType;
            }
            else
            {
                dbContext.LessonEvents.Add(new LessonEvent
                {
                    LessonId = lessonId,
                    UserId = studentId,
                    Type = eventType,
                    IsJustified = false
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> DeleteLessonEventAsync(
        Guid institutionId,
        Guid offeringId,
        Guid lessonId,
        long eventId,
        CancellationToken cancellationToken = default)
    {
        var lessonEvent = await dbContext.LessonEvents
            .FirstOrDefaultAsync(
                item => item.Id == eventId
                    && item.LessonId == lessonId
                    && item.Lesson.LessonTemplate.CourseOfferingId == offeringId
                    && item.Lesson.LessonTemplate.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (lessonEvent is null)
        {
            return Result.Failure("Lesson event was not found.", ResultErrorKind.NotFound);
        }

        var relatedRequests = await dbContext.EventJustificationRequests
            .Where(request => request.LessonEventId == eventId)
            .ToListAsync(cancellationToken);
        if (relatedRequests.Count > 0)
        {
            dbContext.EventJustificationRequests.RemoveRange(relatedRequests);
        }

        dbContext.LessonEvents.Remove(lessonEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private Task<bool> OfferingExistsAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken) =>
        dbContext.CourseOfferings
            .AsNoTracking()
            .AnyAsync(
                offering => offering.Id == offeringId && offering.InstitutionId == institutionId,
                cancellationToken);

    private Task<bool> LessonExistsAsync(
        Guid institutionId,
        Guid offeringId,
        Guid lessonId,
        CancellationToken cancellationToken) =>
        dbContext.Lessons
            .AsNoTracking()
            .AnyAsync(
                lesson => lesson.Id == lessonId
                    && lesson.LessonTemplate.CourseOfferingId == offeringId
                    && lesson.LessonTemplate.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

    private static EnsureLessonResponse ToEnsureResponse(Lesson lesson, LessonTemplate template) =>
        new(lesson.Id, template.DayOfWeek, template.StartTime, template.EndTime, lesson.Date);
}
