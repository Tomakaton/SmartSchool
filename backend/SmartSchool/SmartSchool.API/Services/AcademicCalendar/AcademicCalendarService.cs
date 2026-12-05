using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.AcademicCalendar;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;

namespace SmartSchool.API.Services.AcademicCalendar;

/// <inheritdoc />
public sealed class AcademicCalendarService(ApplicationDbContext dbContext) : IAcademicCalendarService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<AcademicYearResponse>> GetAcademicYearsAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default) =>
        await dbContext.AcademicYears
            .AsNoTracking()
            .Where(year => year.InstitutionId == institutionId)
            .OrderByDescending(year => year.StartDate)
            .ThenBy(year => year.Id)
            .Select(year => new AcademicYearResponse(
                year.Id,
                year.Name,
                year.StartDate,
                year.EndDate,
                year.IsCurrent))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<Result<AcademicYearResponse>> CreateAcademicYearAsync(
        Guid institutionId,
        CreateAcademicYearRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateDateRangeInput(
            "Academic year",
            request.Name,
            request.StartDate,
            request.EndDate,
            out var name,
            out var startDate,
            out var endDate);
        if (validationError is not null)
        {
            return Result<AcademicYearResponse>.Failure(validationError.Error!, validationError.ErrorKind);
        }

        var duplicateName = await dbContext.AcademicYears
            .AsNoTracking()
            .AnyAsync(
                year => year.InstitutionId == institutionId && year.Name == name,
                cancellationToken);
        if (duplicateName)
        {
            return Result<AcademicYearResponse>.Failure(
                $"An academic year named '{name}' already exists in this institution.",
                ResultErrorKind.Conflict);
        }

        if (request.IsCurrent)
        {
            var hasCurrentYear = await dbContext.AcademicYears
                .AsNoTracking()
                .AnyAsync(
                    year => year.InstitutionId == institutionId && year.IsCurrent,
                    cancellationToken);
            if (hasCurrentYear)
            {
                return Result<AcademicYearResponse>.Failure(
                    "Another academic year is already marked as current.",
                    ResultErrorKind.Validation);
            }
        }

        var academicYear = new AcademicYear
        {
            InstitutionId = institutionId,
            Name = name,
            StartDate = startDate,
            EndDate = endDate,
            IsCurrent = request.IsCurrent
        };

        dbContext.AcademicYears.Add(academicYear);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        } pgEx)
        {
            dbContext.ChangeTracker.Clear();
            return MapAcademicYearUniqueViolation<AcademicYearResponse>(pgEx.ConstraintName);
        }

        return Result<AcademicYearResponse>.Success(new AcademicYearResponse(
            academicYear.Id,
            academicYear.Name,
            academicYear.StartDate,
            academicYear.EndDate,
            academicYear.IsCurrent));
    }

    /// <inheritdoc />
    public async Task<Result> UpdateAcademicYearAsync(
        Guid institutionId,
        long academicYearId,
        UpdateAcademicYearRequest request,
        CancellationToken cancellationToken = default)
    {
        var academicYear = await dbContext.AcademicYears
            .FirstOrDefaultAsync(
                year => year.Id == academicYearId && year.InstitutionId == institutionId,
                cancellationToken);

        if (academicYear is null)
        {
            return Result.Failure("Academic year was not found.", ResultErrorKind.NotFound);
        }

        var validationError = ValidateDateRangeInput(
            "Academic year",
            request.Name,
            request.StartDate,
            request.EndDate,
            out var name,
            out var startDate,
            out var endDate);
        if (validationError is not null)
        {
            return validationError;
        }

        var duplicateName = await dbContext.AcademicYears
            .AsNoTracking()
            .AnyAsync(
                year => year.InstitutionId == institutionId
                    && year.Id != academicYearId
                    && year.Name == name,
                cancellationToken);
        if (duplicateName)
        {
            return Result.Failure(
                $"An academic year named '{name}' already exists in this institution.",
                ResultErrorKind.Conflict);
        }

        var targetIsCurrent = request.IsCurrent ?? academicYear.IsCurrent;

        if (targetIsCurrent && !academicYear.IsCurrent)
        {
            var hasOtherCurrentYear = await dbContext.AcademicYears
                .AsNoTracking()
                .AnyAsync(
                    year => year.InstitutionId == institutionId
                        && year.Id != academicYearId
                        && year.IsCurrent,
                    cancellationToken);
            if (hasOtherCurrentYear)
            {
                return Result.Failure(
                    "Another academic year is already marked as current.",
                    ResultErrorKind.Validation);
            }
        }

        var hasStrandedTerms = await dbContext.Terms
            .AsNoTracking()
            .AnyAsync(
                term => term.AcademicYearId == academicYearId
                    && (term.StartDate < startDate || term.EndDate > endDate),
                cancellationToken);
        if (hasStrandedTerms)
        {
            return Result.Failure(
                "Academic year date range cannot exclude existing child terms.",
                ResultErrorKind.Validation);
        }

        academicYear.Name = name;
        academicYear.StartDate = startDate;
        academicYear.EndDate = endDate;
        academicYear.IsCurrent = targetIsCurrent;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        } pgEx)
        {
            dbContext.ChangeTracker.Clear();
            var mapped = MapAcademicYearUniqueViolation<object>(pgEx.ConstraintName);
            return Result.Failure(mapped.Error!, mapped.ErrorKind);
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<TermResponse>>> GetTermsAsync(
        Guid institutionId,
        long academicYearId,
        CancellationToken cancellationToken = default)
    {
        var yearExists = await dbContext.AcademicYears
            .AsNoTracking()
            .AnyAsync(year => year.Id == academicYearId && year.InstitutionId == institutionId, cancellationToken);

        if (!yearExists)
        {
            return Result<IReadOnlyList<TermResponse>>.Failure(
                "Academic year was not found.",
                ResultErrorKind.NotFound);
        }

        IReadOnlyList<TermResponse> terms = await dbContext.Terms
            .AsNoTracking()
            .Where(term => term.AcademicYearId == academicYearId)
            .OrderBy(term => term.StartDate)
            .ThenBy(term => term.Id)
            .Select(term => new TermResponse(
                term.Id,
                term.AcademicYearId,
                term.Name,
                term.StartDate,
                term.EndDate,
                term.IsActive))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<TermResponse>>.Success(terms);
    }

    /// <inheritdoc />
    public async Task<Result<TermResponse>> CreateTermAsync(
        Guid institutionId,
        long academicYearId,
        CreateTermRequest request,
        CancellationToken cancellationToken = default)
    {
        var academicYear = await dbContext.AcademicYears
            .AsNoTracking()
            .FirstOrDefaultAsync(
                year => year.Id == academicYearId && year.InstitutionId == institutionId,
                cancellationToken);

        if (academicYear is null)
        {
            return Result<TermResponse>.Failure("Academic year was not found.", ResultErrorKind.NotFound);
        }

        var validationError = ValidateTermInput(
            request.Name,
            request.StartDate,
            request.EndDate,
            academicYear,
            out var name,
            out var startDate,
            out var endDate);
        if (validationError is not null)
        {
            return Result<TermResponse>.Failure(validationError.Error!, validationError.ErrorKind);
        }

        var duplicateName = await dbContext.Terms
            .AsNoTracking()
            .AnyAsync(
                term => term.AcademicYearId == academicYearId && term.Name == name,
                cancellationToken);
        if (duplicateName)
        {
            return Result<TermResponse>.Failure(
                $"A term named '{name}' already exists in this academic year.",
                ResultErrorKind.Conflict);
        }

        if (request.IsActive)
        {
            var hasActiveTerm = await dbContext.Terms
                .AsNoTracking()
                .AnyAsync(
                    term => term.AcademicYearId == academicYearId && term.IsActive,
                    cancellationToken);
            if (hasActiveTerm)
            {
                return Result<TermResponse>.Failure(
                    "Another term is already active in this academic year.",
                    ResultErrorKind.Validation);
            }
        }

        var term = new Term
        {
            AcademicYearId = academicYearId,
            Name = name,
            StartDate = startDate,
            EndDate = endDate,
            IsActive = request.IsActive
        };

        dbContext.Terms.Add(term);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        } pgEx)
        {
            dbContext.ChangeTracker.Clear();
            return MapTermUniqueViolation<TermResponse>(pgEx.ConstraintName);
        }

        return Result<TermResponse>.Success(new TermResponse(
            term.Id,
            term.AcademicYearId,
            term.Name,
            term.StartDate,
            term.EndDate,
            term.IsActive));
    }

    /// <inheritdoc />
    public async Task<Result> UpdateTermAsync(
        Guid institutionId,
        long academicYearId,
        long termId,
        UpdateTermRequest request,
        CancellationToken cancellationToken = default)
    {
        var term = await dbContext.Terms
            .Include(item => item.AcademicYear)
            .FirstOrDefaultAsync(
                item => item.Id == termId
                    && item.AcademicYearId == academicYearId
                    && item.AcademicYear.InstitutionId == institutionId,
                cancellationToken);

        if (term is null)
        {
            return Result.Failure("Term was not found.", ResultErrorKind.NotFound);
        }

        var validationError = ValidateTermInput(
            request.Name,
            request.StartDate,
            request.EndDate,
            term.AcademicYear,
            out var name,
            out var startDate,
            out var endDate);
        if (validationError is not null)
        {
            return validationError;
        }

        var duplicateName = await dbContext.Terms
            .AsNoTracking()
            .AnyAsync(
                item => item.AcademicYearId == academicYearId
                    && item.Id != termId
                    && item.Name == name,
                cancellationToken);
        if (duplicateName)
        {
            return Result.Failure(
                $"A term named '{name}' already exists in this academic year.",
                ResultErrorKind.Conflict);
        }

        var targetIsActive = request.IsActive ?? term.IsActive;

        if (targetIsActive && !term.IsActive)
        {
            var hasOtherActiveTerm = await dbContext.Terms
                .AsNoTracking()
                .AnyAsync(
                    item => item.AcademicYearId == academicYearId
                        && item.Id != termId
                        && item.IsActive,
                    cancellationToken);
            if (hasOtherActiveTerm)
            {
                return Result.Failure(
                    "Another term is already active in this academic year.",
                    ResultErrorKind.Validation);
            }
        }

        term.Name = name;
        term.StartDate = startDate;
        term.EndDate = endDate;
        term.IsActive = targetIsActive;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        } pgEx)
        {
            dbContext.ChangeTracker.Clear();
            var mapped = MapTermUniqueViolation<object>(pgEx.ConstraintName);
            return Result.Failure(mapped.Error!, mapped.ErrorKind);
        }

        return Result.Success();
    }

    private static Result? ValidateDateRangeInput(
        string entityLabel,
        string rawName,
        DateOnly? rawStartDate,
        DateOnly? rawEndDate,
        out string name,
        out DateOnly startDate,
        out DateOnly endDate)
    {
        name = rawName.Trim();
        startDate = rawStartDate ?? default;
        endDate = rawEndDate ?? default;

        if (string.IsNullOrEmpty(name))
        {
            return Result.Failure($"{entityLabel} name is required.", ResultErrorKind.Validation);
        }

        if (rawStartDate is null || rawEndDate is null)
        {
            return Result.Failure("Start date and end date are required.", ResultErrorKind.Validation);
        }

        if (endDate <= startDate)
        {
            return Result.Failure("End date must be after start date.", ResultErrorKind.Validation);
        }

        return null;
    }

    private static Result? ValidateTermInput(
        string rawName,
        DateOnly? rawStartDate,
        DateOnly? rawEndDate,
        AcademicYear parentYear,
        out string name,
        out DateOnly startDate,
        out DateOnly endDate)
    {
        var baseError = ValidateDateRangeInput(
            "Term",
            rawName,
            rawStartDate,
            rawEndDate,
            out name,
            out startDate,
            out endDate);
        if (baseError is not null)
        {
            return baseError;
        }

        if (startDate < parentYear.StartDate || endDate > parentYear.EndDate)
        {
            return Result.Failure(
                "Term dates must fall within the parent academic year's date range.",
                ResultErrorKind.Validation);
        }

        return null;
    }

    private static Result<T> MapAcademicYearUniqueViolation<T>(string? constraintName) =>
        constraintName == "IX_AcademicYears_InstitutionId_IsCurrent"
            ? Result<T>.Failure("Another academic year is already marked as current.", ResultErrorKind.Validation)
            : Result<T>.Failure("An academic year with that name already exists in this institution.", ResultErrorKind.Conflict);

    private static Result<T> MapTermUniqueViolation<T>(string? constraintName) =>
        constraintName == "IX_Terms_AcademicYearId_IsActive"
            ? Result<T>.Failure("Another term is already active in this academic year.", ResultErrorKind.Validation)
            : Result<T>.Failure("A term with that name already exists in this academic year.", ResultErrorKind.Conflict);
}
