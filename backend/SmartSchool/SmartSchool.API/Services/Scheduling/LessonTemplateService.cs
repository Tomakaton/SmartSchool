using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Scheduling;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.Domain.Scheduling;

namespace SmartSchool.API.Services.Scheduling;

/// <inheritdoc />
public sealed class LessonTemplateService(
    ApplicationDbContext dbContext,
    IScheduleSnapshotLoader snapshotLoader,
    TimeProvider? timeProvider = null) : ILessonTemplateService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<IReadOnlyList<LessonTemplateResponse>> GetLessonTemplatesAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default) =>
        await dbContext.LessonTemplates
            .AsNoTracking()
            .Where(template => template.IsActive && template.CourseOffering.InstitutionId == institutionId)
            .OrderBy(template => template.DayOfWeek)
            .ThenBy(template => template.StartTime)
            .ThenBy(template => template.Id)
            .Select(template => new LessonTemplateResponse(
                template.Id,
                template.CourseOfferingId,
                template.RoomId,
                template.DayOfWeek,
                template.StartTime,
                template.EndTime))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<Result<LessonTemplateResponse>> CreateLessonTemplateAsync(
        Guid institutionId,
        CreateLessonTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationError = await ValidateSlotAndConflictsAsync(
            institutionId,
            request.CourseOfferingId,
            request.RoomId,
            request.DayOfTheWeek,
            request.StartTime,
            request.EndTime,
            excludedTemplateId: null,
            cancellationToken);

        if (validationError is not null)
        {
            return validationError.Conflicts is { Count: > 0 }
                ? Result<LessonTemplateResponse>.Conflict(validationError.Error!, validationError.Conflicts)
                : Result<LessonTemplateResponse>.Failure(validationError.Error!, validationError.ErrorKind);
        }

        var template = new LessonTemplate
        {
            CourseOfferingId = request.CourseOfferingId,
            RoomId = request.RoomId,
            DayOfWeek = request.DayOfTheWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            IsActive = true
        };

        dbContext.LessonTemplates.Add(template);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<LessonTemplateResponse>.Success(new LessonTemplateResponse(
            template.Id,
            template.CourseOfferingId,
            template.RoomId,
            template.DayOfWeek,
            template.StartTime,
            template.EndTime));
    }

    /// <inheritdoc />
    public async Task<Result> UpdateLessonTemplateAsync(
        Guid institutionId,
        long templateId,
        UpdateLessonTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        var template = await dbContext.LessonTemplates
            .FirstOrDefaultAsync(
                item => item.Id == templateId
                    && item.IsActive
                    && item.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (template is null)
        {
            return Result.Failure("Lesson template was not found.", ResultErrorKind.NotFound);
        }

        var validationError = await ValidateSlotAndConflictsAsync(
            institutionId,
            request.CourseOfferingId,
            request.RoomId,
            request.DayOfTheWeek,
            request.StartTime,
            request.EndTime,
            excludedTemplateId: templateId,
            cancellationToken);

        if (validationError is not null)
        {
            return validationError;
        }

        template.CourseOfferingId = request.CourseOfferingId;
        template.RoomId = request.RoomId;
        template.DayOfWeek = request.DayOfTheWeek;
        template.StartTime = request.StartTime;
        template.EndTime = request.EndTime;

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> DeleteLessonTemplateAsync(
        Guid institutionId,
        long templateId,
        CancellationToken cancellationToken = default)
    {
        var template = await dbContext.LessonTemplates
            .FirstOrDefaultAsync(
                item => item.Id == templateId
                    && item.IsActive
                    && item.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (template is null)
        {
            return Result.Failure("Lesson template was not found.", ResultErrorKind.NotFound);
        }

        template.IsActive = false;
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result?> ValidateSlotAndConflictsAsync(
        Guid institutionId,
        Guid courseOfferingId,
        long roomId,
        int dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        long? excludedTemplateId,
        CancellationToken cancellationToken)
    {
        if (dayOfWeek is < LessonTemplate.MinDayOfWeek or > LessonTemplate.MaxDayOfWeek)
        {
            return Result.Failure("Day of week must be between 1 (Monday) and 7 (Sunday).", ResultErrorKind.Validation);
        }

        if (endTime <= startTime)
        {
            return Result.Failure("End time must be after start time.", ResultErrorKind.Validation);
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var offering = await dbContext.CourseOfferings
            .AsNoTracking()
            .Where(item => item.Id == courseOfferingId && item.InstitutionId == institutionId)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.Term.StartDate,
                item.Term.EndDate
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (offering is null)
        {
            return Result.Failure("Course offering was not found.", ResultErrorKind.NotFound);
        }

        var room = await dbContext.Rooms
            .AsNoTracking()
            .Where(item => item.Id == roomId && item.Building.InstitutionId == institutionId)
            .Select(item => new { item.Id, item.RoomNumber, item.Capacity })
            .FirstOrDefaultAsync(cancellationToken);

        if (room is null)
        {
            return Result.Failure("Room was not found.", ResultErrorKind.NotFound);
        }

        var activeEnrollmentCount = await dbContext.Enrollments
            .AsNoTracking()
            .CountAsync(
                enrollment =>
                    enrollment.CourseOfferingId == courseOfferingId
                    && enrollment.Status == EnrollmentStatus.Active
                    && enrollment.EnrolledFrom <= today.Value
                    && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value),
                cancellationToken);

        if (activeEnrollmentCount > room.Capacity)
        {
            return Result.Failure(
                $"Room {room.RoomNumber} capacity ({room.Capacity}) is smaller than the active enrollment count ({activeEnrollmentCount}).",
                ResultErrorKind.Conflict);
        }

        var snapshot = await snapshotLoader.LoadAsync(institutionId, today.Value, cancellationToken);
        var candidate = new CandidateLessonSlot(
            offering.Id,
            offering.Name,
            room.Id,
            room.RoomNumber,
            new TimeSlot(dayOfWeek, startTime, endTime),
            new DateWindow(offering.StartDate, offering.EndDate),
            excludedTemplateId);

        var conflicts = ScheduleConflictDetector.DetectForLessonTemplate(candidate, snapshot);
        if (conflicts.Count > 0)
        {
            return Result.Conflict("Scheduling Conflict Detected", conflicts);
        }

        return null;
    }
}
