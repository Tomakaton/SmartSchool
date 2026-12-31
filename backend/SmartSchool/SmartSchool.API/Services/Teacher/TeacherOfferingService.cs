using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Teacher;
using SmartSchool.API.Data;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Teacher;

/// <inheritdoc />
public sealed class TeacherOfferingService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : ITeacherOfferingService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<TeacherCourseOfferingResponse>>> GetAssignedOfferingsAsync(
        Guid institutionId,
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<IReadOnlyList<TeacherCourseOfferingResponse>>.Failure(
                "Institution was not found.",
                ResultErrorKind.NotFound);
        }

        var offeringRows = await dbContext.CourseOfferings
            .AsNoTracking()
            .Where(offering =>
                offering.InstitutionId == institutionId
                && offering.Instructors.Any(instructor =>
                    instructor.InstructorUserId == teacherId
                    && (instructor.ValidFrom == null || instructor.ValidFrom <= today.Value)
                    && (instructor.ValidTo == null || instructor.ValidTo >= today.Value)))
            .OrderBy(offering => offering.Name)
            .ThenBy(offering => offering.Id)
            .Select(offering => new
            {
                offering.Id,
                offering.Name,
                CourseName = offering.Course.Name,
                offering.GradeLevel,
                offering.Units,
                StudentCount = offering.Enrollments.Count(enrollment =>
                    enrollment.Status == EnrollmentStatus.Active
                    && enrollment.EnrolledFrom <= today.Value
                    && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value))
            })
            .ToListAsync(cancellationToken);

        IReadOnlyList<TeacherCourseOfferingResponse> items = offeringRows
            .Select(row => new TeacherCourseOfferingResponse(
                row.Id,
                row.Name,
                row.CourseName,
                row.GradeLevel,
                row.Units,
                row.StudentCount))
            .ToList();

        return Result<IReadOnlyList<TeacherCourseOfferingResponse>>.Success(items);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<TeacherOfferingStudentResponse>>> GetOfferingStudentsAsync(
        Guid institutionId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<IReadOnlyList<TeacherOfferingStudentResponse>>.Failure(
                "Institution was not found.",
                ResultErrorKind.NotFound);
        }

        var offering = await dbContext.CourseOfferings
            .AsNoTracking()
            .Where(item => item.Id == offeringId && item.InstitutionId == institutionId)
            .Select(item => new { item.Id, item.Term.AcademicYearId })
            .FirstOrDefaultAsync(cancellationToken);

        if (offering is null)
        {
            return Result<IReadOnlyList<TeacherOfferingStudentResponse>>.Failure(
                "Course offering was not found.",
                ResultErrorKind.NotFound);
        }

        var enrolledStudents = await dbContext.Enrollments
            .AsNoTracking()
            .Where(enrollment =>
                enrollment.CourseOfferingId == offeringId
                && enrollment.Status == EnrollmentStatus.Active
                && enrollment.EnrolledFrom <= today.Value
                && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today.Value))
            .OrderBy(enrollment => enrollment.StudentUser.UserInfo != null ? enrollment.StudentUser.UserInfo.LastName : string.Empty)
            .ThenBy(enrollment => enrollment.StudentUser.UserInfo != null ? enrollment.StudentUser.UserInfo.FirstName : string.Empty)
            .ThenBy(enrollment => enrollment.StudentUserId)
            .Select(enrollment => new
            {
                Id = enrollment.StudentUserId,
                FirstName = enrollment.StudentUser.UserInfo != null ? enrollment.StudentUser.UserInfo.FirstName : string.Empty,
                LastName = enrollment.StudentUser.UserInfo != null ? enrollment.StudentUser.UserInfo.LastName : string.Empty
            })
            .ToListAsync(cancellationToken);

        if (enrolledStudents.Count == 0)
        {
            return Result<IReadOnlyList<TeacherOfferingStudentResponse>>.Success([]);
        }

        var studentIds = enrolledStudents.Select(student => student.Id).ToList();
        var homeroomRows = await dbContext.HomeroomAssignments
            .AsNoTracking()
            .Where(assignment =>
                studentIds.Contains(assignment.StudentUserId)
                && assignment.Homeroom.AcademicYearId == offering.AcademicYearId
                && assignment.AssignedFrom <= today.Value
                && (assignment.AssignedTo == null || assignment.AssignedTo >= today.Value))
            .Select(assignment => new { assignment.StudentUserId, assignment.Homeroom.Name })
            .ToListAsync(cancellationToken);

        var homeroomByStudentId = homeroomRows
            .GroupBy(row => row.StudentUserId)
            .ToDictionary(group => group.Key, group => group.First().Name);

        IReadOnlyList<TeacherOfferingStudentResponse> items = enrolledStudents
            .Select(student => new TeacherOfferingStudentResponse(
                student.Id,
                student.FirstName,
                student.LastName,
                homeroomByStudentId.GetValueOrDefault(student.Id)))
            .ToList();

        return Result<IReadOnlyList<TeacherOfferingStudentResponse>>.Success(items);
    }
}
