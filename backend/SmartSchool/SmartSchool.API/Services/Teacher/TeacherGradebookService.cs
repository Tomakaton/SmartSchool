using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.Domain.Grading;

namespace SmartSchool.API.Services.Teacher;

/// <inheritdoc />
public sealed class TeacherGradebookService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : ITeacherGradebookService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AssessmentResponse>>> GetAssessmentsAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        if (!await OfferingExistsAsync(institutionId, offeringId, cancellationToken))
        {
            return Result<IReadOnlyList<AssessmentResponse>>.Failure(
                "Course offering was not found.",
                ResultErrorKind.NotFound);
        }

        IReadOnlyList<AssessmentResponse> assessments = await dbContext.Assessments
            .AsNoTracking()
            .Where(assessment => assessment.CourseOfferingId == offeringId)
            .OrderBy(assessment => assessment.Name)
            .ThenBy(assessment => assessment.Id)
            .Select(assessment => new AssessmentResponse(
                assessment.Id,
                assessment.Name,
                assessment.Type,
                assessment.Weight,
                assessment.MaxScore,
                assessment.IsExternal,
                assessment.IsPublished))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<AssessmentResponse>>.Success(assessments);
    }

    /// <inheritdoc />
    public async Task<Result<AssessmentResponse>> CreateAssessmentAsync(
        Guid institutionId,
        Guid offeringId,
        CreateAssessmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateAssessmentFields(request.Name, request.Weight, request.MaxScore, out var name);
        if (validationError is not null)
        {
            return Result<AssessmentResponse>.Failure(validationError.Error!, validationError.ErrorKind);
        }

        if (!await OfferingExistsAsync(institutionId, offeringId, cancellationToken))
        {
            return Result<AssessmentResponse>.Failure("Course offering was not found.", ResultErrorKind.NotFound);
        }

        var existingWeightSum = await dbContext.Assessments
            .AsNoTracking()
            .Where(item => item.CourseOfferingId == offeringId)
            .SumAsync(item => (int?)item.Weight, cancellationToken) ?? 0;

        if (existingWeightSum + request.Weight > Assessment.RequiredTotalWeight)
        {
            return Result<AssessmentResponse>.Failure(
                $"Total assessment weight cannot exceed {Assessment.RequiredTotalWeight} (current total is {existingWeightSum}).",
                ResultErrorKind.Validation);
        }

        var assessment = new Assessment
        {
            CourseOfferingId = offeringId,
            Name = name,
            Type = request.Type,
            Weight = request.Weight,
            MaxScore = request.MaxScore,
            IsExternal = request.IsExternal,
            IsPublished = false
        };

        dbContext.Assessments.Add(assessment);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<AssessmentResponse>.Success(ToResponse(assessment));
    }

    /// <inheritdoc />
    public async Task<Result<AssessmentResponse>> UpdateAssessmentAsync(
        Guid institutionId,
        Guid offeringId,
        Guid assessmentId,
        UpdateAssessmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateAssessmentFields(request.Name, request.Weight, request.MaxScore, out var name);
        if (validationError is not null)
        {
            return Result<AssessmentResponse>.Failure(validationError.Error!, validationError.ErrorKind);
        }

        var assessment = await dbContext.Assessments
            .Include(item => item.CourseOffering)
            .ThenInclude(offering => offering.Term)
            .FirstOrDefaultAsync(
                item => item.Id == assessmentId
                    && item.CourseOfferingId == offeringId
                    && item.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (assessment is null)
        {
            return Result<AssessmentResponse>.Failure("Assessment was not found.", ResultErrorKind.NotFound);
        }

        var otherWeightSum = await dbContext.Assessments
            .AsNoTracking()
            .Where(item => item.CourseOfferingId == offeringId && item.Id != assessmentId)
            .SumAsync(item => (int?)item.Weight, cancellationToken) ?? 0;

        if (otherWeightSum + request.Weight > Assessment.RequiredTotalWeight)
        {
            return Result<AssessmentResponse>.Failure(
                $"Total assessment weight cannot exceed {Assessment.RequiredTotalWeight} (other assessments total {otherWeightSum}).",
                ResultErrorKind.Validation);
        }

        if (request.MaxScore < assessment.MaxScore)
        {
            var hasHigherRecordedScore = await dbContext.AssessmentResults
                .AsNoTracking()
                .AnyAsync(
                    result => result.AssessmentId == assessmentId && result.RawScore > request.MaxScore,
                    cancellationToken);

            if (hasHigherRecordedScore)
            {
                return Result<AssessmentResponse>.Failure(
                    "Cannot reduce maxScore below an already recorded student score.",
                    ResultErrorKind.Validation);
            }
        }

        var targetIsExternal = request.IsExternal ?? assessment.IsExternal;
        var affectsPublishedGrades = assessment.Weight != request.Weight
            || assessment.MaxScore != request.MaxScore
            || assessment.IsExternal != targetIsExternal;

        assessment.Name = name;
        assessment.Type = request.Type;
        assessment.Weight = request.Weight;
        assessment.MaxScore = request.MaxScore;
        assessment.IsExternal = targetIsExternal;

        if (assessment.IsPublished && affectsPublishedGrades)
        {
            assessment.IsPublished = false;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result<AssessmentResponse>.Success(ToResponse(assessment));
    }

    /// <inheritdoc />
    public async Task<Result> DeleteAssessmentAsync(
        Guid institutionId,
        Guid offeringId,
        Guid assessmentId,
        CancellationToken cancellationToken = default)
    {
        var assessment = await dbContext.Assessments
            .Include(item => item.CourseOffering)
            .ThenInclude(offering => offering.Term)
            .FirstOrDefaultAsync(
                item => item.Id == assessmentId
                    && item.CourseOfferingId == offeringId
                    && item.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (assessment is null)
        {
            return Result.Failure("Assessment was not found.", ResultErrorKind.NotFound);
        }

        if (assessment.IsPublished)
        {
            return Result.Failure(
                "Cannot delete a published assessment.",
                ResultErrorKind.Conflict);
        }

        var hasResults = await dbContext.AssessmentResults
            .AsNoTracking()
            .AnyAsync(result => result.AssessmentId == assessmentId, cancellationToken);

        if (hasResults)
        {
            return Result.Failure(
                "Cannot delete an assessment that already has recorded student scores.",
                ResultErrorKind.Conflict);
        }

        dbContext.Assessments.Remove(assessment);
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AssessmentStudentGradeResponse>>> GetAssessmentResultsAsync(
        Guid institutionId,
        Guid offeringId,
        Guid assessmentId,
        CancellationToken cancellationToken = default)
    {
        var assessmentExists = await dbContext.Assessments
            .AsNoTracking()
            .AnyAsync(
                item => item.Id == assessmentId
                    && item.CourseOfferingId == offeringId
                    && item.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (!assessmentExists)
        {
            return Result<IReadOnlyList<AssessmentStudentGradeResponse>>.Failure(
                "Assessment was not found.",
                ResultErrorKind.NotFound);
        }

        IReadOnlyList<AssessmentStudentGradeResponse> results = await dbContext.AssessmentResults
            .AsNoTracking()
            .Where(result => result.AssessmentId == assessmentId)
            .OrderBy(result => result.StudentUser.UserInfo != null ? result.StudentUser.UserInfo.LastName : string.Empty)
            .ThenBy(result => result.StudentUser.UserInfo != null ? result.StudentUser.UserInfo.FirstName : string.Empty)
            .ThenBy(result => result.StudentUserId)
            .Select(result => new AssessmentStudentGradeResponse(
                result.StudentUserId,
                result.StudentUser.UserInfo != null ? result.StudentUser.UserInfo.FirstName : string.Empty,
                result.StudentUser.UserInfo != null ? result.StudentUser.UserInfo.LastName : string.Empty,
                result.RawScore,
                result.RecordedAt))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<AssessmentStudentGradeResponse>>.Success(results);
    }

    /// <inheritdoc />
    public async Task<Result<RecordAssessmentScoreResponse>> RecordScoreAsync(
        Guid institutionId,
        Guid offeringId,
        Guid studentId,
        Guid assessmentId,
        Guid recorderUserId,
        RecordAssessmentScoreRequest request,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<RecordAssessmentScoreResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var assessment = await dbContext.Assessments
            .Include(item => item.CourseOffering)
            .ThenInclude(offering => offering.Term)
            .FirstOrDefaultAsync(
                item => item.Id == assessmentId
                    && item.CourseOfferingId == offeringId
                    && item.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (assessment is null)
        {
            return Result<RecordAssessmentScoreResponse>.Failure("Assessment was not found.", ResultErrorKind.NotFound);
        }

        if (request.RawScore < 0 || request.RawScore > assessment.MaxScore)
        {
            return Result<RecordAssessmentScoreResponse>.Failure(
                $"Raw score must be between 0 and {assessment.MaxScore}.",
                ResultErrorKind.Validation);
        }

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                enrollment =>
                    enrollment.CourseOfferingId == offeringId
                    && enrollment.StudentUserId == studentId
                    && enrollment.Status == EnrollmentStatus.Active
                    && enrollment.EnrolledFrom <= today.Value
                    && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value),
                cancellationToken);

        if (!isEnrolled)
        {
            return Result<RecordAssessmentScoreResponse>.Failure(
                "Student is not actively enrolled in this course offering.",
                ResultErrorKind.Validation);
        }

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var existingResult = await dbContext.AssessmentResults
            .FirstOrDefaultAsync(
                result => result.AssessmentId == assessmentId && result.StudentUserId == studentId,
                cancellationToken);

        if (existingResult is null)
        {
            existingResult = new AssessmentResult
            {
                AssessmentId = assessmentId,
                StudentUserId = studentId,
                RawScore = request.RawScore,
                RecordedAt = utcNow,
                RecordedByUserId = recorderUserId
            };
            dbContext.AssessmentResults.Add(existingResult);
        }
        else
        {
            existingResult.RawScore = request.RawScore;
            existingResult.RecordedAt = utcNow;
            existingResult.RecordedByUserId = recorderUserId;
        }

        var wasPublished = assessment.IsPublished;
        if (wasPublished)
        {
            assessment.IsPublished = false;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (wasPublished)
        {
            await RecalculateFinalOutcomesAsync(
                offeringId,
                [studentId],
                assessment.CourseOffering.Term.EndDate,
                today.Value,
                utcNow,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return Result<RecordAssessmentScoreResponse>.Success(new RecordAssessmentScoreResponse(
            existingResult.Id,
            existingResult.AssessmentId,
            existingResult.StudentUserId,
            existingResult.RawScore,
            existingResult.RecordedAt));
    }

    /// <inheritdoc />
    public async Task<Result> PublishAssessmentAsync(
        Guid institutionId,
        Guid offeringId,
        Guid assessmentId,
        Guid publisherUserId,
        PublishAssessmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var assessment = await dbContext.Assessments
            .Include(item => item.CourseOffering)
            .ThenInclude(offering => offering.Term)
            .FirstOrDefaultAsync(
                item => item.Id == assessmentId
                    && item.CourseOfferingId == offeringId
                    && item.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (assessment is null)
        {
            return Result.Failure("Assessment was not found.", ResultErrorKind.NotFound);
        }

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        if (!request.IsPublished)
        {
            assessment.IsPublished = false;
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }

        var totalWeight = await dbContext.Assessments
            .AsNoTracking()
            .Where(item => item.CourseOfferingId == offeringId)
            .SumAsync(item => (int?)item.Weight, cancellationToken) ?? 0;

        if (totalWeight != Assessment.RequiredTotalWeight)
        {
            return Result.Failure(
                $"Assessment weights must total {Assessment.RequiredTotalWeight} before publishing (current total is {totalWeight}).",
                ResultErrorKind.Validation);
        }

        assessment.IsPublished = true;
        assessment.PublishedAt = utcNow;
        assessment.PublishedByUserId = publisherUserId;
        await dbContext.SaveChangesAsync(cancellationToken);

        var enrolledStudentIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(enrollment =>
                enrollment.CourseOfferingId == offeringId
                && enrollment.Status == EnrollmentStatus.Active
                && enrollment.EnrolledFrom <= today.Value
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value))
            .Select(enrollment => enrollment.StudentUserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (enrolledStudentIds.Count > 0)
        {
            await RecalculateFinalOutcomesAsync(
                offeringId,
                enrolledStudentIds,
                assessment.CourseOffering.Term.EndDate,
                today.Value,
                utcNow,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }

    private async Task RecalculateFinalOutcomesAsync(
        Guid offeringId,
        IReadOnlyList<Guid> studentIds,
        DateOnly termEndDate,
        DateOnly today,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var publishedAssessments = await dbContext.Assessments
            .AsNoTracking()
            .Where(item => item.CourseOfferingId == offeringId && item.IsPublished)
            .Select(item => new { item.Id, item.Weight, item.MaxScore })
            .ToListAsync(cancellationToken);

        if (publishedAssessments.Count == 0)
        {
            return;
        }

        var publishedAssessmentIds = publishedAssessments.Select(item => item.Id).ToList();
        var results = await dbContext.AssessmentResults
            .AsNoTracking()
            .Where(result =>
                publishedAssessmentIds.Contains(result.AssessmentId)
                && studentIds.Contains(result.StudentUserId))
            .Select(result => new { result.StudentUserId, result.AssessmentId, result.RawScore })
            .ToListAsync(cancellationToken);

        var resultsByStudent = results
            .GroupBy(result => result.StudentUserId)
            .ToDictionary(
                group => group.Key,
                group => group.ToDictionary(item => item.AssessmentId, item => item.RawScore));

        var latestVersionByStudent = await dbContext.FinalOutcomes
            .AsNoTracking()
            .Where(outcome => outcome.CourseOfferingId == offeringId && studentIds.Contains(outcome.StudentUserId))
            .GroupBy(outcome => outcome.StudentUserId)
            .Select(group => new { StudentUserId = group.Key, MaxVersion = group.Max(o => o.Version) })
            .ToDictionaryAsync(item => item.StudentUserId, item => item.MaxVersion, cancellationToken);

        var isFinal = today > termEndDate;

        foreach (var studentId in studentIds)
        {
            resultsByStudent.TryGetValue(studentId, out var studentScores);
            var components = publishedAssessments.Select(item => new PublishedAssessmentScore(
                item.Weight,
                item.MaxScore,
                studentScores is not null && studentScores.TryGetValue(item.Id, out var rawScore)
                    ? rawScore
                    : null));

            var calculatedScore = FinalOutcomeCalculator.CalculateWeightedPercentage(components);
            if (calculatedScore is null)
            {
                continue;
            }

            var nextVersion = latestVersionByStudent.GetValueOrDefault(studentId) + 1;
            dbContext.FinalOutcomes.Add(new FinalOutcome
            {
                CourseOfferingId = offeringId,
                StudentUserId = studentId,
                FinalScore = calculatedScore.Value,
                Version = nextVersion,
                CalculatedAt = utcNow,
                IsFinal = isFinal
            });
        }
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

    private static Result? ValidateAssessmentFields(string rawName, int weight, int maxScore, out string name)
    {
        name = rawName?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(name))
        {
            return Result.Failure("Assessment name is required.", ResultErrorKind.Validation);
        }

        if (weight is < Assessment.MinWeight or > Assessment.MaxWeight)
        {
            return Result.Failure(
                $"Assessment weight must be between {Assessment.MinWeight} and {Assessment.MaxWeight}.",
                ResultErrorKind.Validation);
        }

        if (maxScore < 1)
        {
            return Result.Failure("Max score must be at least 1.", ResultErrorKind.Validation);
        }

        return null;
    }

    private static AssessmentResponse ToResponse(Assessment assessment) =>
        new(
            assessment.Id,
            assessment.Name,
            assessment.Type,
            assessment.Weight,
            assessment.MaxScore,
            assessment.IsExternal,
            assessment.IsPublished);
}
