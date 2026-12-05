using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Institutions;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Services.Admin;

/// <inheritdoc />
public sealed class AdminInstitutionService(
    ApplicationDbContext dbContext,
    IInstitutionProvisioningService provisioningService,
    IRoleResolutionService roleResolutionService,
    TimeProvider? timeProvider = null) : IAdminInstitutionService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<PagedResponse<AdminInstitutionSummaryResponse>> GetInstitutionsAsync(
        InstitutionStatus? status,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (status is { } filterStatus && !Enum.IsDefined(filterStatus))
        {
            return new PagedResponse<AdminInstitutionSummaryResponse>(0, []);
        }

        var query = dbContext.Institutions.AsNoTracking();
        if (status is { } validStatus)
        {
            query = query.Where(institution => institution.Status == validStatus);
        }

        var total = await query.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return new PagedResponse<AdminInstitutionSummaryResponse>(total, []);
        }

        var items = await query
            .OrderByDescending(institution => institution.DateCreated)
            .ThenBy(institution => institution.Id)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(institution => new AdminInstitutionSummaryResponse(
                institution.Id,
                institution.Name,
                institution.Type,
                institution.Status,
                institution.DateCreated))
            .ToListAsync(cancellationToken);

        return new PagedResponse<AdminInstitutionSummaryResponse>(total, items);
    }

    /// <inheritdoc />
    public async Task<Result<CreateInstitutionResponse>> CreateInstitutionAsync(
        CreateInstitutionRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await provisioningService.ProvisionAsync(
            new ProvisionInstitutionCommand(
                request.Name,
                request.InstitutionType,
                request.Address,
                request.TimeZoneId,
                request.AdminEmail,
                request.AdminFirstName,
                request.AdminLastName),
            cancellationToken);

        if (!result.Succeeded)
        {
            return Result<CreateInstitutionResponse>.Failure(result.Error!, result.ErrorKind);
        }

        var provisioned = result.Value!;
        return Result<CreateInstitutionResponse>.Success(new CreateInstitutionResponse(
            provisioned.InstitutionId,
            provisioned.Name,
            provisioned.Status,
            provisioned.InitialAdminUserId));
    }

    /// <inheritdoc />
    public async Task<PagedResponse<AdminRegistrationRequestSummaryResponse>> GetRegistrationRequestsAsync(
        InstitutionRegistrationRequestStatus? status,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (status is { } filterStatus && !Enum.IsDefined(filterStatus))
        {
            return new PagedResponse<AdminRegistrationRequestSummaryResponse>(0, []);
        }

        var query = dbContext.InstitutionRegistrationRequests.AsNoTracking();
        if (status is { } validStatus)
        {
            query = query.Where(request => request.Status == validStatus);
        }

        var total = await query.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return new PagedResponse<AdminRegistrationRequestSummaryResponse>(total, []);
        }

        var items = await query
            .OrderByDescending(request => request.SubmittedAt)
            .ThenBy(request => request.Id)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(request => new AdminRegistrationRequestSummaryResponse(
                request.Id,
                request.InstitutionName,
                request.InstitutionType,
                request.ContactEmail,
                request.ContactFirstName,
                request.ContactLastName,
                request.Status,
                request.SubmittedAt))
            .ToListAsync(cancellationToken);

        return new PagedResponse<AdminRegistrationRequestSummaryResponse>(total, items);
    }

    /// <inheritdoc />
    public async Task<Result> ReviewRegistrationRequestAsync(
        Guid requestId,
        Guid reviewerUserId,
        ReviewInstitutionRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Decision is not { } decision || !Enum.IsDefined(decision))
        {
            return Result.Failure("A valid review decision is required.", ResultErrorKind.Validation);
        }

        var entity = await dbContext.InstitutionRegistrationRequests
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

        if (entity is null)
        {
            return Result.Failure("Registration request was not found.", ResultErrorKind.NotFound);
        }

        if (entity.Status != InstitutionRegistrationRequestStatus.Pending)
        {
            return Result.Failure(
                "Registration request has already been reviewed.",
                ResultErrorKind.Conflict);
        }

        switch (decision)
        {
            case RegistrationRequestDecision.Rejected when string.IsNullOrWhiteSpace(request.RejectionReason):
                return Result.Failure(
                    "A rejection reason is required when rejecting a registration request.",
                    ResultErrorKind.Validation);

            case RegistrationRequestDecision.Approved when !string.IsNullOrWhiteSpace(request.RejectionReason):
                return Result.Failure(
                    "Rejection reason must not be provided when approving a registration request.",
                    ResultErrorKind.Validation);
        }

        var reviewerExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(user => user.Id == reviewerUserId, cancellationToken);
        if (!reviewerExists)
        {
            return Result.Failure("Reviewer user was not found.", ResultErrorKind.Unauthorized);
        }

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        if (decision == RegistrationRequestDecision.Rejected)
        {
            entity.Status = InstitutionRegistrationRequestStatus.Rejected;
            entity.ReviewedAt = utcNow;
            entity.ReviewedByUserId = reviewerUserId;
            entity.RejectionReason = request.RejectionReason!.Trim();

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                dbContext.ChangeTracker.Clear();
                return Result.Failure(
                    "Registration request has already been reviewed.",
                    ResultErrorKind.Conflict);
            }

            return Result.Success();
        }

        entity.Status = InstitutionRegistrationRequestStatus.Approved;
        entity.ReviewedAt = utcNow;
        entity.ReviewedByUserId = reviewerUserId;
        entity.RejectionReason = null;

        Result<ProvisionedInstitutionResult> provisionResult;
        try
        {
            provisionResult = await provisioningService.ProvisionAsync(
                new ProvisionInstitutionCommand(
                    entity.InstitutionName,
                    entity.InstitutionType,
                    entity.Address,
                    entity.TimeZoneId,
                    entity.ContactEmail,
                    entity.ContactFirstName,
                    entity.ContactLastName,
                    entity.GovernmentId,
                    entity.DateOfBirth,
                    entity.Gender,
                    entity.PhoneNumber),
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            return Result.Failure(
                "Registration request has already been reviewed.",
                ResultErrorKind.Conflict);
        }

        if (!provisionResult.Succeeded)
        {
            dbContext.ChangeTracker.Clear();
            return Result.Failure(provisionResult.Error!, provisionResult.ErrorKind);
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> UpdateInstitutionStatusAsync(
        Guid institutionId,
        UpdateInstitutionStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Status is not { } targetStatus || !Enum.IsDefined(targetStatus))
        {
            return Result.Failure("A valid institution status is required.", ResultErrorKind.Validation);
        }

        var institution = await dbContext.Institutions
            .FirstOrDefaultAsync(i => i.Id == institutionId, cancellationToken);

        if (institution is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        institution.Status = targetStatus;
        await dbContext.SaveChangesAsync(cancellationToken);

        roleResolutionService.EvictInstitution(institutionId);

        return Result.Success();
    }
}
