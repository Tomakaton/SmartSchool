using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Offerings;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Scheduling;
using SmartSchool.Domain.Scheduling;

namespace SmartSchool.API.Services.Offerings;

/// <inheritdoc />
public sealed class CourseOfferingService(
    ApplicationDbContext dbContext,
    IScheduleSnapshotLoader snapshotLoader,
    TimeProvider? timeProvider = null) : ICourseOfferingService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<IReadOnlyList<CourseOfferingResponse>> GetOfferingsAsync(
        Guid institutionId,
        long? termId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return [];
        }

        var query = dbContext.CourseOfferings
            .AsNoTracking()
            .Where(offering => offering.InstitutionId == institutionId);

        if (termId is { } targetTermId)
        {
            query = query.Where(offering => offering.TermId == targetTermId);
        }

        return await query
            .OrderBy(offering => offering.TermId)
            .ThenBy(offering => offering.Name)
            .ThenBy(offering => offering.Id)
            .Select(offering => new CourseOfferingResponse(
                offering.Id,
                offering.CourseId,
                offering.TermId,
                offering.Name,
                offering.GradeLevel,
                offering.Units,
                offering.Instructors
                    .Where(instructor => instructor.ValidTo == null || instructor.ValidTo >= today.Value)
                    .OrderBy(instructor => instructor.Id)
                    .Select(instructor => new CourseOfferingInstructorSummaryResponse(
                        instructor.Id,
                        instructor.InstructorUserId,
                        instructor.InstructorRole,
                        instructor.ValidFrom,
                        instructor.ValidTo))
                    .ToList()))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<CourseOfferingResponse>> CreateOfferingAsync(
        Guid institutionId,
        CreateCourseOfferingRequest request,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Result<CourseOfferingResponse>.Failure("Course offering name is required.", ResultErrorKind.Validation);
        }

        if (request.GradeLevel is < Course.MinGradeLevel or > Course.MaxGradeLevel)
        {
            return Result<CourseOfferingResponse>.Failure(
                $"Grade level must be between {Course.MinGradeLevel} and {Course.MaxGradeLevel}.",
                ResultErrorKind.Validation);
        }

        if (request.Units < 1)
        {
            return Result<CourseOfferingResponse>.Failure("Units must be at least 1.", ResultErrorKind.Validation);
        }

        var course = await dbContext.Courses
            .AsNoTracking()
            .Where(item => item.Id == request.CourseId && item.InstitutionId == institutionId)
            .Select(item => new { item.Id, item.IsActive })
            .FirstOrDefaultAsync(cancellationToken);
        if (course is null)
        {
            return Result<CourseOfferingResponse>.Failure("Course was not found.", ResultErrorKind.NotFound);
        }

        if (!course.IsActive)
        {
            return Result<CourseOfferingResponse>.Failure(
                "Cannot create an offering for an inactive course.",
                ResultErrorKind.Validation);
        }

        var termExists = await dbContext.Terms
            .AsNoTracking()
            .AnyAsync(
                term => term.Id == request.TermId && term.AcademicYear.InstitutionId == institutionId,
                cancellationToken);
        if (!termExists)
        {
            return Result<CourseOfferingResponse>.Failure("Term was not found.", ResultErrorKind.NotFound);
        }

        var duplicate = await dbContext.CourseOfferings
            .AsNoTracking()
            .AnyAsync(
                offering => offering.CourseId == request.CourseId
                    && offering.TermId == request.TermId
                    && offering.Name == name,
                cancellationToken);
        if (duplicate)
        {
            return Result<CourseOfferingResponse>.Failure(
                $"A course offering named '{name}' already exists for this course and term.",
                ResultErrorKind.Conflict);
        }

        var offering = new CourseOffering
        {
            InstitutionId = institutionId,
            CourseId = request.CourseId,
            TermId = request.TermId,
            Name = name,
            GradeLevel = request.GradeLevel,
            Units = request.Units
        };

        dbContext.CourseOfferings.Add(offering);

        var saveResult = await SaveWithConflictAsync(
            $"A course offering named '{name}' already exists for this course and term.",
            cancellationToken);
        if (!saveResult.Succeeded)
        {
            return Result<CourseOfferingResponse>.Failure(saveResult.Error!, saveResult.ErrorKind);
        }

        return Result<CourseOfferingResponse>.Success(new CourseOfferingResponse(
            offering.Id,
            offering.CourseId,
            offering.TermId,
            offering.Name,
            offering.GradeLevel,
            offering.Units,
            []));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<CourseInstructorResponse>>> GetInstructorsAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<IReadOnlyList<CourseInstructorResponse>>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var offeringExists = await dbContext.CourseOfferings
            .AsNoTracking()
            .AnyAsync(offering => offering.Id == offeringId && offering.InstitutionId == institutionId, cancellationToken);
        if (!offeringExists)
        {
            return Result<IReadOnlyList<CourseInstructorResponse>>.Failure(
                "Course offering was not found.",
                ResultErrorKind.NotFound);
        }

        IReadOnlyList<CourseInstructorResponse> instructors = await dbContext.CourseInstructors
            .AsNoTracking()
            .Where(instructor =>
                instructor.CourseOfferingId == offeringId
                && (instructor.ValidTo == null || instructor.ValidTo >= today.Value))
            .OrderBy(instructor => instructor.Id)
            .Select(instructor => new CourseInstructorResponse(
                instructor.Id,
                instructor.CourseOfferingId,
                instructor.InstructorUserId,
                instructor.InstructorRole,
                instructor.ValidFrom,
                instructor.ValidTo))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<CourseInstructorResponse>>.Success(instructors);
    }

    /// <inheritdoc />
    public async Task<Result<CourseInstructorResponse>> AssignInstructorAsync(
        Guid institutionId,
        Guid offeringId,
        AssignCourseInstructorRequest request,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<CourseInstructorResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var offering = await dbContext.CourseOfferings
            .AsNoTracking()
            .Include(item => item.Term)
            .FirstOrDefaultAsync(
                item => item.Id == offeringId && item.InstitutionId == institutionId,
                cancellationToken);
        if (offering is null)
        {
            return Result<CourseInstructorResponse>.Failure("Course offering was not found.", ResultErrorKind.NotFound);
        }

        if (!await HasActiveRoleAsync(institutionId, request.InstructorUserId, RoleNames.Teacher, today.Value, cancellationToken))
        {
            return Result<CourseInstructorResponse>.Failure("Teacher was not found in this institution.", ResultErrorKind.NotFound);
        }

        var dateError = ValidateInstructorDates(request.ValidFrom, request.ValidTo, offering.Term);
        if (dateError is not null)
        {
            return Result<CourseInstructorResponse>.Failure(dateError.Error!, dateError.ErrorKind);
        }

        var conflictResult = await CheckInstructorScheduleConflictsAsync(
            institutionId,
            offering,
            request.InstructorUserId,
            request.ValidFrom,
            request.ValidTo,
            excludedAssignmentId: null,
            today.Value,
            cancellationToken);
        if (conflictResult is not null)
        {
            return Result<CourseInstructorResponse>.Conflict(conflictResult.Error!, conflictResult.Conflicts!);
        }

        var assignment = new CourseInstructor
        {
            CourseOfferingId = offeringId,
            InstructorUserId = request.InstructorUserId,
            InstructorRole = request.InstructorRole,
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo
        };

        dbContext.CourseInstructors.Add(assignment);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<CourseInstructorResponse>.Success(new CourseInstructorResponse(
            assignment.Id,
            assignment.CourseOfferingId,
            assignment.InstructorUserId,
            assignment.InstructorRole,
            assignment.ValidFrom,
            assignment.ValidTo));
    }

    /// <inheritdoc />
    public async Task<Result> UpdateInstructorAsync(
        Guid institutionId,
        Guid offeringId,
        long assignmentId,
        UpdateCourseInstructorRequest request,
        CancellationToken cancellationToken = default)
    {
        var assignment = await dbContext.CourseInstructors
            .Include(item => item.CourseOffering)
            .ThenInclude(offering => offering.Term)
            .FirstOrDefaultAsync(
                item => item.Id == assignmentId
                    && item.CourseOfferingId == offeringId
                    && item.CourseOffering.InstitutionId == institutionId,
                cancellationToken);

        if (assignment is null)
        {
            return Result.Failure("Instructor assignment was not found.", ResultErrorKind.NotFound);
        }

        var dateError = ValidateInstructorDates(request.ValidFrom, request.ValidTo, assignment.CourseOffering.Term);
        if (dateError is not null)
        {
            return dateError;
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var conflictResult = await CheckInstructorScheduleConflictsAsync(
            institutionId,
            assignment.CourseOffering,
            assignment.InstructorUserId,
            request.ValidFrom,
            request.ValidTo,
            excludedAssignmentId: assignmentId,
            today.Value,
            cancellationToken);
        if (conflictResult is not null)
        {
            return conflictResult;
        }

        assignment.InstructorRole = request.InstructorRole;
        assignment.ValidFrom = request.ValidFrom;
        assignment.ValidTo = request.ValidTo;

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> RemoveInstructorAsync(
        Guid institutionId,
        Guid offeringId,
        long assignmentId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var assignment = await dbContext.CourseInstructors
            .FirstOrDefaultAsync(
                item => item.Id == assignmentId
                    && item.CourseOfferingId == offeringId
                    && item.CourseOffering.InstitutionId == institutionId
                    && (item.ValidTo == null || item.ValidTo >= today.Value),
                cancellationToken);

        if (assignment is null)
        {
            return Result.Failure("Instructor assignment was not found.", ResultErrorKind.NotFound);
        }

        if (assignment.ValidFrom is null || assignment.ValidFrom < today.Value)
        {
            assignment.ValidTo = today.Value.AddDays(-1);
        }
        else
        {
            dbContext.CourseInstructors.Remove(assignment);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<PagedResponse<OfferingStudentResponse>>> GetEnrolledStudentsAsync(
        Guid institutionId,
        Guid offeringId,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<PagedResponse<OfferingStudentResponse>>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var offeringExists = await dbContext.CourseOfferings
            .AsNoTracking()
            .AnyAsync(offering => offering.Id == offeringId && offering.InstitutionId == institutionId, cancellationToken);
        if (!offeringExists)
        {
            return Result<PagedResponse<OfferingStudentResponse>>.Failure(
                "Course offering was not found.",
                ResultErrorKind.NotFound);
        }

        var query = dbContext.Enrollments
            .AsNoTracking()
            .Where(enrollment =>
                enrollment.CourseOfferingId == offeringId
                && enrollment.Status == EnrollmentStatus.Active
                && enrollment.EnrolledFrom <= today.Value
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value));

        var total = await query.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return Result<PagedResponse<OfferingStudentResponse>>.Success(
                new PagedResponse<OfferingStudentResponse>(total, []));
        }

        var items = await query
            .OrderBy(enrollment => enrollment.StudentUser.UserInfo != null ? enrollment.StudentUser.UserInfo.LastName : string.Empty)
            .ThenBy(enrollment => enrollment.StudentUser.UserInfo != null ? enrollment.StudentUser.UserInfo.FirstName : string.Empty)
            .ThenBy(enrollment => enrollment.StudentUserId)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(enrollment => new OfferingStudentResponse(
                enrollment.StudentUserId,
                enrollment.StudentUser.UserInfo != null ? enrollment.StudentUser.UserInfo.FirstName : string.Empty,
                enrollment.StudentUser.UserInfo != null ? enrollment.StudentUser.UserInfo.LastName : string.Empty,
                enrollment.EnrolledFrom,
                enrollment.EnrolledTo,
                enrollment.Status))
            .ToListAsync(cancellationToken);

        return Result<PagedResponse<OfferingStudentResponse>>.Success(
            new PagedResponse<OfferingStudentResponse>(total, items));
    }

    /// <inheritdoc />
    public async Task<Result<EnrollStudentResponse>> EnrollStudentAsync(
        Guid institutionId,
        Guid offeringId,
        EnrollStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<EnrollStudentResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var offeringExists = await dbContext.CourseOfferings
            .AsNoTracking()
            .AnyAsync(offering => offering.Id == offeringId && offering.InstitutionId == institutionId, cancellationToken);
        if (!offeringExists)
        {
            return Result<EnrollStudentResponse>.Failure("Course offering was not found.", ResultErrorKind.NotFound);
        }

        if (!await HasActiveRoleAsync(institutionId, request.StudentId, RoleNames.Student, today.Value, cancellationToken))
        {
            return Result<EnrollStudentResponse>.Failure("Student was not found in this institution.", ResultErrorKind.NotFound);
        }

        var openEnrollments = await dbContext.Enrollments
            .Where(enrollment =>
                enrollment.CourseOfferingId == offeringId
                && enrollment.StudentUserId == request.StudentId
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value))
            .ToListAsync(cancellationToken);

        if (openEnrollments.Any(enrollment =>
                enrollment.Status == EnrollmentStatus.Active && enrollment.EnrolledFrom <= today.Value))
        {
            return Result<EnrollStudentResponse>.Failure(
                "Student is already actively enrolled in this course offering.",
                ResultErrorKind.Conflict);
        }

        foreach (var futureOpen in openEnrollments.Where(enrollment =>
                     enrollment.EnrolledFrom > today.Value && enrollment.EnrolledTo == null))
        {
            dbContext.Enrollments.Remove(futureOpen);
        }

        var enrollment = new Enrollment
        {
            CourseOfferingId = offeringId,
            StudentUserId = request.StudentId,
            Status = EnrollmentStatus.Active,
            EnrolledFrom = today.Value
        };

        dbContext.Enrollments.Add(enrollment);

        var saveResult = await SaveWithConflictAsync(
            "Student is already actively enrolled in this course offering.",
            cancellationToken);
        if (!saveResult.Succeeded)
        {
            return Result<EnrollStudentResponse>.Failure(saveResult.Error!, saveResult.ErrorKind);
        }

        return Result<EnrollStudentResponse>.Success(new EnrollStudentResponse(
            offeringId,
            request.StudentId,
            enrollment.Status,
            enrollment.EnrolledFrom));
    }

    /// <inheritdoc />
    public async Task<Result> UnenrollStudentAsync(
        Guid institutionId,
        Guid offeringId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var offeringExists = await dbContext.CourseOfferings
            .AsNoTracking()
            .AnyAsync(offering => offering.Id == offeringId && offering.InstitutionId == institutionId, cancellationToken);
        if (!offeringExists)
        {
            return Result.Failure("Course offering was not found.", ResultErrorKind.NotFound);
        }

        var openEnrollments = await dbContext.Enrollments
            .Where(enrollment =>
                enrollment.CourseOfferingId == offeringId
                && enrollment.StudentUserId == studentId
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value))
            .ToListAsync(cancellationToken);

        if (!openEnrollments.Any(enrollment =>
                enrollment.Status == EnrollmentStatus.Active && enrollment.EnrolledFrom <= today.Value))
        {
            return Result.Failure(
                "Student does not have an active enrollment in this course offering.",
                ResultErrorKind.NotFound);
        }

        foreach (var enrollment in openEnrollments)
        {
            if (enrollment.EnrolledFrom < today.Value)
            {
                enrollment.EnrolledTo = today.Value.AddDays(-1);
                enrollment.Status = EnrollmentStatus.Ended;
            }
            else
            {
                dbContext.Enrollments.Remove(enrollment);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result?> CheckInstructorScheduleConflictsAsync(
        Guid institutionId,
        CourseOffering offering,
        Guid instructorUserId,
        DateOnly? validFrom,
        DateOnly? validTo,
        long? excludedAssignmentId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var effectiveStart = validFrom is { } from && from > offering.Term.StartDate ? from : offering.Term.StartDate;
        var effectiveEnd = validTo is { } to && to < offering.Term.EndDate ? to : offering.Term.EndDate;
        if (effectiveEnd < effectiveStart)
        {
            return null;
        }

        var instructorName = await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == instructorUserId)
            .Select(user => user.UserInfo != null
                ? (user.UserInfo.FirstName + " " + user.UserInfo.LastName).Trim()
                : user.Email)
            .FirstOrDefaultAsync(cancellationToken) ?? "Instructor";

        var snapshot = await snapshotLoader.LoadAsync(institutionId, today, cancellationToken);
        var candidate = new CandidateInstructorAssignment(
            offering.Id,
            offering.Name,
            instructorUserId,
            instructorName,
            new DateWindow(effectiveStart, effectiveEnd),
            excludedAssignmentId);

        var conflicts = ScheduleConflictDetector.DetectForInstructorAssignment(candidate, snapshot);
        return conflicts.Count > 0
            ? Result.Conflict("Instructor Schedule Conflict", conflicts)
            : null;
    }

    private static Result? ValidateInstructorDates(DateOnly? validFrom, DateOnly? validTo, Term term)
    {
        if (validFrom is { } from && validTo is { } to && to < from)
        {
            return Result.Failure("Instructor validTo date must be on or after validFrom.", ResultErrorKind.Validation);
        }

        if (validFrom is { } start && (start < term.StartDate || start > term.EndDate))
        {
            return Result.Failure("Instructor validFrom must fall within the offering's term dates.", ResultErrorKind.Validation);
        }

        if (validTo is { } end && (end < term.StartDate || end > term.EndDate))
        {
            return Result.Failure("Instructor validTo must fall within the offering's term dates.", ResultErrorKind.Validation);
        }

        return null;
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

    private async Task<Result> SaveWithConflictAsync(string conflictMessage, CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            dbContext.ChangeTracker.Clear();
            return Result.Failure(conflictMessage, ResultErrorKind.Conflict);
        }
    }
}
