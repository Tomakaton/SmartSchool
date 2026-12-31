using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Student;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Student;

/// <inheritdoc />
public sealed class StudentPortalService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : IStudentPortalService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<StudentParentInfoResponse>>> GetParentsInfoAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var (today, accessError) = await ResolveAndAuthorizeAccessAsync(
            institutionId,
            callerUserId,
            studentId,
            allowParent: false,
            cancellationToken);
        if (accessError is not null)
        {
            return Result<IReadOnlyList<StudentParentInfoResponse>>.Failure(accessError.Error!, accessError.ErrorKind);
        }

        IReadOnlyList<StudentParentInfoResponse> parents = await dbContext.ParentChildRelations
            .AsNoTracking()
            .Where(relation =>
                relation.ChildUserId == studentId
                && relation.ValidFrom <= today
                && (relation.ValidTo == null || relation.ValidTo >= today)
                && relation.ParentUser.RoleAssignments.Any(assignment =>
                    assignment.InstitutionId == institutionId
                    && assignment.Role.Name == RoleNames.Parent
                    && assignment.Role.IsActive
                    && assignment.ValidFrom <= today
                    && (assignment.ValidTo == null || assignment.ValidTo >= today)))
            .OrderBy(relation => relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.LastName : string.Empty)
            .ThenBy(relation => relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.FirstName : string.Empty)
            .ThenBy(relation => relation.ParentUserId)
            .Select(relation => new StudentParentInfoResponse(
                relation.ParentUserId,
                relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.FirstName : string.Empty,
                relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.LastName : string.Empty,
                relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.GovernmentId : null,
                relation.ParentUser.UserInfo != null ? relation.ParentUser.UserInfo.PhoneNumber : null))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<StudentParentInfoResponse>>.Success(parents);
    }

    /// <inheritdoc />
    public async Task<Result<PagedResponse<StudentLessonEventResponse>>> GetLessonEventsAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var (today, accessError) = await ResolveAndAuthorizeAccessAsync(
            institutionId,
            callerUserId,
            studentId,
            allowParent: true,
            cancellationToken);
        if (accessError is not null)
        {
            return Result<PagedResponse<StudentLessonEventResponse>>.Failure(accessError.Error!, accessError.ErrorKind);
        }

        var currentTermId = await GetCurrentTermIdAsync(institutionId, cancellationToken);
        if (currentTermId is null)
        {
            return Result<PagedResponse<StudentLessonEventResponse>>.Success(
                new PagedResponse<StudentLessonEventResponse>(0, []));
        }

        var query = dbContext.LessonEvents
            .AsNoTracking()
            .Where(lessonEvent =>
                lessonEvent.UserId == studentId
                && lessonEvent.Lesson.LessonTemplate.CourseOffering.InstitutionId == institutionId
                && lessonEvent.Lesson.LessonTemplate.CourseOffering.TermId == currentTermId.Value);

        var total = await query.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return Result<PagedResponse<StudentLessonEventResponse>>.Success(
                new PagedResponse<StudentLessonEventResponse>(total, []));
        }

        var rows = await query
            .OrderByDescending(lessonEvent => lessonEvent.Lesson.Date)
            .ThenByDescending(lessonEvent => lessonEvent.Lesson.LessonTemplate.StartTime)
            .ThenByDescending(lessonEvent => lessonEvent.Id)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(lessonEvent => new
            {
                lessonEvent.Id,
                lessonEvent.Type,
                lessonEvent.IsJustified,
                LessonId = lessonEvent.LessonId,
                OfferingId = lessonEvent.Lesson.LessonTemplate.CourseOfferingId,
                CourseName = lessonEvent.Lesson.LessonTemplate.CourseOffering.Course.Name,
                lessonEvent.Lesson.Date,
                lessonEvent.Lesson.LessonTemplate.StartTime
            })
            .ToListAsync(cancellationToken);

        var instructorNames = await LoadPrimaryInstructorNamesByOfferingAsync(
            rows.Select(row => row.OfferingId).Distinct().ToList(),
            today,
            cancellationToken);

        var items = rows
            .Select(row => new StudentLessonEventResponse(
                row.Id,
                row.Type,
                row.IsJustified,
                new StudentLessonEventLessonResponse(
                    row.LessonId,
                    row.CourseName,
                    instructorNames.GetValueOrDefault(row.OfferingId, string.Empty),
                    row.Date,
                    row.StartTime)))
            .ToList();

        return Result<PagedResponse<StudentLessonEventResponse>>.Success(
            new PagedResponse<StudentLessonEventResponse>(total, items));
    }

    /// <inheritdoc />
    public async Task<Result<SubmitJustificationResponse>> SubmitJustificationAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        long eventId,
        SubmitJustificationRequest request,
        CancellationToken cancellationToken = default)
    {
        var (_, accessError) = await ResolveAndAuthorizeAccessAsync(
            institutionId,
            callerUserId,
            studentId,
            allowParent: false,
            cancellationToken);
        if (accessError is not null)
        {
            return Result<SubmitJustificationResponse>.Failure(accessError.Error!, accessError.ErrorKind);
        }

        var message = request.Message?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(message) || message.Length > 1000)
        {
            return Result<SubmitJustificationResponse>.Failure(
                "Justification message must be between 1 and 1000 characters.",
                ResultErrorKind.Validation);
        }

        var lessonEvent = await dbContext.LessonEvents
            .AsNoTracking()
            .Where(item =>
                item.Id == eventId
                && item.UserId == studentId
                && item.Lesson.LessonTemplate.CourseOffering.InstitutionId == institutionId)
            .Select(item => new { item.Id, item.IsJustified })
            .FirstOrDefaultAsync(cancellationToken);

        if (lessonEvent is null)
        {
            return Result<SubmitJustificationResponse>.Failure("Lesson event was not found.", ResultErrorKind.NotFound);
        }

        if (lessonEvent.IsJustified)
        {
            return Result<SubmitJustificationResponse>.Failure(
                "This lesson event is already justified.",
                ResultErrorKind.Conflict);
        }

        var hasPendingRequest = await dbContext.EventJustificationRequests
            .AsNoTracking()
            .AnyAsync(
                item => item.LessonEventId == eventId && !item.WasHandled,
                cancellationToken);

        if (hasPendingRequest)
        {
            return Result<SubmitJustificationResponse>.Failure(
                "A justification request for this lesson event is already pending.",
                ResultErrorKind.Conflict);
        }

        var justificationRequest = new EventJustificationRequest
        {
            LessonEventId = eventId,
            UserId = callerUserId,
            Message = message,
            SentAt = _timeProvider.GetUtcNow().UtcDateTime,
            WasHandled = false
        };

        dbContext.EventJustificationRequests.Add(justificationRequest);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            dbContext.ChangeTracker.Clear();
            return Result<SubmitJustificationResponse>.Failure(
                "A justification request for this lesson event is already pending.",
                ResultErrorKind.Conflict);
        }

        return Result<SubmitJustificationResponse>.Success(new SubmitJustificationResponse(
            justificationRequest.Id,
            justificationRequest.Message,
            justificationRequest.SentAt,
            justificationRequest.WasHandled));
    }

    /// <inheritdoc />
    public async Task<Result<PagedResponse<StudentGradeResponse>>> GetGradesAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var (today, accessError) = await ResolveAndAuthorizeAccessAsync(
            institutionId,
            callerUserId,
            studentId,
            allowParent: true,
            cancellationToken);
        if (accessError is not null)
        {
            return Result<PagedResponse<StudentGradeResponse>>.Failure(accessError.Error!, accessError.ErrorKind);
        }

        var query = dbContext.AssessmentResults
            .AsNoTracking()
            .Where(result =>
                result.StudentUserId == studentId
                && result.Assessment.CourseOffering.InstitutionId == institutionId
                && result.Assessment.IsPublished);

        var total = await query.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return Result<PagedResponse<StudentGradeResponse>>.Success(
                new PagedResponse<StudentGradeResponse>(total, []));
        }

        var rows = await query
            .OrderByDescending(result => result.RecordedAt)
            .ThenBy(result => result.Id)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(result => new
            {
                result.Id,
                Score = result.RawScore,
                AssessmentId = result.AssessmentId,
                result.Assessment.Name,
                result.Assessment.Type,
                result.Assessment.Weight,
                result.Assessment.MaxScore,
                OfferingId = result.Assessment.CourseOfferingId,
                CourseName = result.Assessment.CourseOffering.Course.Name
            })
            .ToListAsync(cancellationToken);

        var instructorNames = await LoadPrimaryInstructorNamesByOfferingAsync(
            rows.Select(row => row.OfferingId).Distinct().ToList(),
            today,
            cancellationToken);

        var items = rows
            .Select(row => new StudentGradeResponse(
                row.Id,
                row.Score,
                new StudentGradeAssessmentResponse(
                    row.AssessmentId,
                    row.Name,
                    row.Type,
                    row.Weight,
                    row.MaxScore,
                    row.CourseName,
                    instructorNames.GetValueOrDefault(row.OfferingId, string.Empty))))
            .ToList();

        return Result<PagedResponse<StudentGradeResponse>>.Success(
            new PagedResponse<StudentGradeResponse>(total, items));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<StudentFinalOutcomeResponse>>> GetFinalOutcomesAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var (_, accessError) = await ResolveAndAuthorizeAccessAsync(
            institutionId,
            callerUserId,
            studentId,
            allowParent: true,
            cancellationToken);
        if (accessError is not null)
        {
            return Result<IReadOnlyList<StudentFinalOutcomeResponse>>.Failure(accessError.Error!, accessError.ErrorKind);
        }

        IReadOnlyList<StudentFinalOutcomeResponse> outcomes = await dbContext.FinalOutcomes
            .AsNoTracking()
            .Where(outcome =>
                outcome.StudentUserId == studentId
                && outcome.CourseOffering.InstitutionId == institutionId)
            .OrderBy(outcome => outcome.CourseOffering.Course.Name)
            .ThenBy(outcome => outcome.CourseOfferingId)
            .ThenByDescending(outcome => outcome.Version)
            .Select(outcome => new StudentFinalOutcomeResponse(
                outcome.CourseOfferingId,
                outcome.CourseOffering.Course.Name,
                outcome.FinalScore,
                outcome.Version,
                outcome.CalculatedAt,
                outcome.IsFinal))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<StudentFinalOutcomeResponse>>.Success(outcomes);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<StudentScheduleItemResponse>>> GetScheduleAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var (today, accessError) = await ResolveAndAuthorizeAccessAsync(
            institutionId,
            callerUserId,
            studentId,
            allowParent: true,
            cancellationToken);
        if (accessError is not null)
        {
            return Result<IReadOnlyList<StudentScheduleItemResponse>>.Failure(accessError.Error!, accessError.ErrorKind);
        }

        var currentTermId = await GetCurrentTermIdAsync(institutionId, cancellationToken);
        if (currentTermId is null)
        {
            return Result<IReadOnlyList<StudentScheduleItemResponse>>.Success([]);
        }

        var activeOfferingIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(enrollment =>
                enrollment.StudentUserId == studentId
                && enrollment.Status == EnrollmentStatus.Active
                && enrollment.EnrolledFrom <= today
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today)
                && enrollment.CourseOffering.InstitutionId == institutionId
                && enrollment.CourseOffering.TermId == currentTermId.Value)
            .Select(enrollment => enrollment.CourseOfferingId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (activeOfferingIds.Count == 0)
        {
            return Result<IReadOnlyList<StudentScheduleItemResponse>>.Success([]);
        }

        var rows = await dbContext.LessonTemplates
            .AsNoTracking()
            .Where(template => template.IsActive && activeOfferingIds.Contains(template.CourseOfferingId))
            .OrderBy(template => template.DayOfWeek)
            .ThenBy(template => template.StartTime)
            .ThenBy(template => template.Id)
            .Select(template => new
            {
                template.Id,
                template.CourseOfferingId,
                template.DayOfWeek,
                template.StartTime,
                template.EndTime,
                Room = template.Room.RoomNumber,
                CourseName = template.CourseOffering.Course.Name
            })
            .ToListAsync(cancellationToken);

        var instructorNames = await LoadPrimaryInstructorNamesByOfferingAsync(
            rows.Select(row => row.CourseOfferingId).Distinct().ToList(),
            today,
            cancellationToken);

        IReadOnlyList<StudentScheduleItemResponse> schedule = rows
            .Select(row => new StudentScheduleItemResponse(
                row.Id,
                row.DayOfWeek,
                row.StartTime,
                row.EndTime,
                row.Room,
                row.CourseName,
                instructorNames.GetValueOrDefault(row.CourseOfferingId, string.Empty)))
            .ToList();

        return Result<IReadOnlyList<StudentScheduleItemResponse>>.Success(schedule);
    }

    private async Task<(DateOnly Today, Result? Error)> ResolveAndAuthorizeAccessAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid studentId,
        bool allowParent,
        CancellationToken cancellationToken)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return (default, Result.Failure("Student was not found.", ResultErrorKind.NotFound));
        }

        var targetIsActiveStudent = await HasActiveRoleAsync(
            institutionId,
            studentId,
            RoleNames.Student,
            today.Value,
            cancellationToken);

        if (!targetIsActiveStudent)
        {
            return (default, Result.Failure("Student was not found.", ResultErrorKind.NotFound));
        }

        if (callerUserId == studentId)
        {
            return (today.Value, null);
        }

        if (allowParent)
        {
            var callerIsActiveParent = await HasActiveRoleAsync(
                institutionId,
                callerUserId,
                RoleNames.Parent,
                today.Value,
                cancellationToken);

            if (callerIsActiveParent)
            {
                var hasActiveLink = await dbContext.ParentChildRelations
                    .AsNoTracking()
                    .AnyAsync(
                        relation =>
                            relation.ParentUserId == callerUserId
                            && relation.ChildUserId == studentId
                            && relation.ValidFrom <= today.Value
                            && (relation.ValidTo == null || relation.ValidTo >= today.Value),
                        cancellationToken);

                if (hasActiveLink)
                {
                    return (today.Value, null);
                }
            }
        }

        return (default, Result.Failure("Student was not found.", ResultErrorKind.NotFound));
    }

    private Task<bool> HasActiveRoleAsync(
        Guid institutionId,
        Guid userId,
        string roleName,
        DateOnly today,
        CancellationToken cancellationToken) =>
        dbContext.RoleAssignments
            .AsNoTracking()
            .AnyAsync(
                assignment =>
                    assignment.InstitutionId == institutionId
                    && assignment.UserId == userId
                    && assignment.Role.Name == roleName
                    && assignment.Role.IsActive
                    && assignment.ValidFrom <= today
                    && (assignment.ValidTo == null || assignment.ValidTo >= today),
                cancellationToken);

    private Task<long?> GetCurrentTermIdAsync(
        Guid institutionId,
        CancellationToken cancellationToken) =>
        dbContext.Terms
            .AsNoTracking()
            .Where(term =>
                term.IsActive
                && term.AcademicYear.InstitutionId == institutionId
                && term.AcademicYear.IsCurrent)
            .OrderByDescending(term => term.StartDate)
            .ThenByDescending(term => term.Id)
            .Select(term => (long?)term.Id)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<Dictionary<Guid, string>> LoadPrimaryInstructorNamesByOfferingAsync(
        IReadOnlyCollection<Guid> offeringIds,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (offeringIds.Count == 0)
        {
            return [];
        }

        var rows = await dbContext.CourseInstructors
            .AsNoTracking()
            .Where(assignment => offeringIds.Contains(assignment.CourseOfferingId))
            .Select(assignment => new
            {
                assignment.Id,
                assignment.CourseOfferingId,
                assignment.InstructorRole,
                assignment.ValidFrom,
                assignment.ValidTo,
                FirstName = assignment.InstructorUser.UserInfo != null ? assignment.InstructorUser.UserInfo.FirstName : null,
                LastName = assignment.InstructorUser.UserInfo != null ? assignment.InstructorUser.UserInfo.LastName : null,
                assignment.InstructorUser.Email
            })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(row => row.CourseOfferingId)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var selected = group
                        .OrderByDescending(row =>
                            (row.ValidFrom == null || row.ValidFrom <= today)
                            && (row.ValidTo == null || row.ValidTo >= today))
                        .ThenBy(row => row.InstructorRole switch
                        {
                            InstructorRole.Primary => 0,
                            InstructorRole.Substitute => 1,
                            InstructorRole.CoTeacher => 2,
                            InstructorRole.TeacherAssistant => 3,
                            _ => 4
                        })
                        .ThenBy(row => row.Id)
                        .First();

                    var fullName = $"{selected.FirstName} {selected.LastName}".Trim();
                    return string.IsNullOrEmpty(fullName) ? selected.Email : fullName;
                });
    }
}
