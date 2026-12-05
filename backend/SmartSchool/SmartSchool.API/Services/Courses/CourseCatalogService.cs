using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Courses;
using SmartSchool.API.Data;
using SmartSchool.API.Models;

namespace SmartSchool.API.Services.Courses;

/// <inheritdoc />
public sealed class CourseCatalogService(ApplicationDbContext dbContext) : ICourseCatalogService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<CourseResponse>> GetCoursesAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Courses
            .AsNoTracking()
            .Where(course => course.InstitutionId == institutionId)
            .OrderBy(course => course.GradeLevel)
            .ThenBy(course => course.Name)
            .ThenBy(course => course.Id)
            .Select(course => new CourseResponse(
                course.Id,
                course.Name,
                course.GradeLevel,
                course.DefaultUnits))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<Result<CourseResponse>> CreateCourseAsync(
        Guid institutionId,
        CreateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateCourseInput(
            request.Name,
            request.GradeLevel,
            request.DefaultUnits,
            out var name);
        if (validationError is not null)
        {
            return Result<CourseResponse>.Failure(validationError.Error!, validationError.ErrorKind);
        }

        var duplicate = await dbContext.Courses
            .AsNoTracking()
            .AnyAsync(
                course => course.InstitutionId == institutionId
                    && course.Name == name
                    && course.GradeLevel == request.GradeLevel,
                cancellationToken);
        if (duplicate)
        {
            return Result<CourseResponse>.Failure(
                $"A course named '{name}' for grade level {request.GradeLevel} already exists.",
                ResultErrorKind.Conflict);
        }

        var course = new Course
        {
            InstitutionId = institutionId,
            Name = name,
            GradeLevel = request.GradeLevel,
            DefaultUnits = request.DefaultUnits,
            IsActive = true
        };

        dbContext.Courses.Add(course);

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
            return Result<CourseResponse>.Failure(
                $"A course named '{name}' for grade level {request.GradeLevel} already exists.",
                ResultErrorKind.Conflict);
        }

        return Result<CourseResponse>.Success(new CourseResponse(
            course.Id,
            course.Name,
            course.GradeLevel,
            course.DefaultUnits));
    }

    /// <inheritdoc />
    public async Task<Result> UpdateCourseAsync(
        Guid institutionId,
        Guid courseId,
        UpdateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = await dbContext.Courses
            .FirstOrDefaultAsync(
                item => item.Id == courseId && item.InstitutionId == institutionId,
                cancellationToken);

        if (course is null)
        {
            return Result.Failure("Course was not found.", ResultErrorKind.NotFound);
        }

        var targetGradeLevel = request.GradeLevel ?? course.GradeLevel;
        var validationError = ValidateCourseInput(
            request.Name,
            targetGradeLevel,
            request.DefaultUnits,
            out var name);
        if (validationError is not null)
        {
            return validationError;
        }

        var duplicate = await dbContext.Courses
            .AsNoTracking()
            .AnyAsync(
                item => item.InstitutionId == institutionId
                    && item.Id != courseId
                    && item.Name == name
                    && item.GradeLevel == targetGradeLevel,
                cancellationToken);
        if (duplicate)
        {
            return Result.Failure(
                $"A course named '{name}' for grade level {targetGradeLevel} already exists.",
                ResultErrorKind.Conflict);
        }

        course.Name = name;
        course.DefaultUnits = request.DefaultUnits;
        course.GradeLevel = targetGradeLevel;
        if (request.IsActive is { } isActive)
        {
            course.IsActive = isActive;
        }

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
            return Result.Failure(
                $"A course named '{name}' for grade level {targetGradeLevel} already exists.",
                ResultErrorKind.Conflict);
        }

        return Result.Success();
    }

    private static Result? ValidateCourseInput(
        string rawName,
        int gradeLevel,
        int defaultUnits,
        out string name)
    {
        name = rawName.Trim();

        if (string.IsNullOrEmpty(name))
        {
            return Result.Failure("Course name is required.", ResultErrorKind.Validation);
        }

        if (gradeLevel is < Course.MinGradeLevel or > Course.MaxGradeLevel)
        {
            return Result.Failure(
                $"Grade level must be between {Course.MinGradeLevel} and {Course.MaxGradeLevel}.",
                ResultErrorKind.Validation);
        }

        if (defaultUnits < 1)
        {
            return Result.Failure("Default units must be at least 1.", ResultErrorKind.Validation);
        }

        return null;
    }
}
