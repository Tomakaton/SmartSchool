using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;
using SmartSchool.API.Data;

namespace SmartSchool.API.Services.Teacher;

/// <inheritdoc />
public sealed class TeacherJustificationService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : ITeacherJustificationService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<PagedResponse<JustificationRequestSummaryResponse>>> GetJustificationRequestsAsync(
        Guid institutionId,
        Guid offeringId,
        bool? wasHandled,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var offeringExists = await dbContext.CourseOfferings
            .AsNoTracking()
            .AnyAsync(
                offering => offering.Id == offeringId && offering.InstitutionId == institutionId,
                cancellationToken);
        if (!offeringExists)
        {
            return Result<PagedResponse<JustificationRequestSummaryResponse>>.Failure(
                "Course offering was not found.",
                ResultErrorKind.NotFound);
        }

        var query = dbContext.EventJustificationRequests
            .AsNoTracking()
            .Where(request =>
                request.LessonEvent.Lesson.LessonTemplate.CourseOfferingId == offeringId
                && request.LessonEvent.Lesson.LessonTemplate.CourseOffering.InstitutionId == institutionId);

        if (wasHandled is { } handledFilter)
        {
            query = query.Where(request => request.WasHandled == handledFilter);
        }

        var total = await query.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return Result<PagedResponse<JustificationRequestSummaryResponse>>.Success(
                new PagedResponse<JustificationRequestSummaryResponse>(total, []));
        }

        var items = await query
            .OrderByDescending(request => request.SentAt)
            .ThenBy(request => request.Id)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(request => new JustificationRequestSummaryResponse(
                request.Id,
                request.WasHandled,
                request.LessonEventId,
                request.LessonEvent.UserId))
            .ToListAsync(cancellationToken);

        return Result<PagedResponse<JustificationRequestSummaryResponse>>.Success(
            new PagedResponse<JustificationRequestSummaryResponse>(total, items));
    }

    /// <inheritdoc />
    public async Task<Result<JustificationRequestDetailResponse>> GetJustificationRequestDetailAsync(
        Guid institutionId,
        Guid offeringId,
        long justificationRequestId,
        CancellationToken cancellationToken = default)
    {
        var detail = await dbContext.EventJustificationRequests
            .AsNoTracking()
            .Where(request =>
                request.Id == justificationRequestId
                && request.LessonEvent.Lesson.LessonTemplate.CourseOfferingId == offeringId
                && request.LessonEvent.Lesson.LessonTemplate.CourseOffering.InstitutionId == institutionId)
            .Select(request => new JustificationRequestDetailResponse(
                request.Id,
                request.Message,
                request.SentAt,
                request.WasHandled,
                request.LessonEvent.UserId,
                request.LessonEventId))
            .FirstOrDefaultAsync(cancellationToken);

        return detail is null
            ? Result<JustificationRequestDetailResponse>.Failure(
                "Justification request was not found.",
                ResultErrorKind.NotFound)
            : Result<JustificationRequestDetailResponse>.Success(detail);
    }

    /// <inheritdoc />
    public async Task<Result> ReviewJustificationRequestAsync(
        Guid institutionId,
        Guid offeringId,
        long justificationRequestId,
        Guid reviewerUserId,
        ReviewJustificationRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.EventJustificationRequests
            .Include(item => item.LessonEvent)
            .FirstOrDefaultAsync(
                item => item.Id == justificationRequestId
                    && item.LessonEvent.Lesson.LessonTemplate.CourseOfferingId == offeringId
                    && item.LessonEvent.Lesson.LessonTemplate.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (entity is null)
        {
            return Result.Failure("Justification request was not found.", ResultErrorKind.NotFound);
        }

        if (entity.WasHandled)
        {
            return Result.Failure(
                "Justification request has already been handled.",
                ResultErrorKind.Conflict);
        }

        entity.WasHandled = true;
        entity.HandledByUserId = reviewerUserId;
        entity.HandledAt = _timeProvider.GetUtcNow().UtcDateTime;
        entity.LessonEvent.IsJustified = request.IsJustified;

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
