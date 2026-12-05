using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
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
        var query = dbContext.Institutions.AsNoTracking();
        if (status is { } requestedStatus)
        {
            if (!Enum.IsDefined(requestedStatus))
            {
                return new PagedResponse<AdminInstitutionSummaryResponse>(0, []);
            }

            query = query.Where(institution => institution.Status == requestedStatus);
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
        var query = dbContext.InstitutionRegistrationRequests.AsNoTracking();
        if (status is { } requestedStatus)
        {
            if (!Enum.IsDefined(requestedStatus))
            {
                return new PagedResponse<AdminRegistrationRequestSummaryResponse>(0, []);
            }

            query = query.Where(registrationRequest => registrationRequest.Status == requestedStatus);
        }

        var total = await query.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return new PagedResponse<AdminRegistrationRequestSummaryResponse>(total, []);
        }

        var items = await query
            .OrderByDescending(registrationRequest => registrationRequest.SubmittedAt)
            .ThenBy(registrationRequest => registrationRequest.Id)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(registrationRequest => new AdminRegistrationRequestSummaryResponse(
                registrationRequest.Id,
                registrationRequest.InstitutionName,
                registrationRequest.InstitutionType,
                registrationRequest.ContactEmail,
                registrationRequest.ContactFirstName,
                registrationRequest.ContactLastName,
                registrationRequest.Status,
                registrationRequest.SubmittedAt))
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

        var registrationRequest = await dbContext.InstitutionRegistrationRequests
            .FirstOrDefaultAsync(item => item.Id == requestId, cancellationToken);

        if (registrationRequest is null)
        {
            return Result.Failure("Registration request was not found.", ResultErrorKind.NotFound);
        }

        if (registrationRequest.Status != InstitutionRegistrationRequestStatus.Pending)
        {
            return Result.Failure(
                "Registration request has already been reviewed.",
                ResultErrorKind.Conflict);
        }

        var reasonValidationError = ValidateReviewReason(decision, request.RejectionReason);
        if (reasonValidationError is not null)
        {
            return reasonValidationError;
        }

        var reviewerExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(user => user.Id == reviewerUserId, cancellationToken);
        if (!reviewerExists)
        {
            return Result.Failure("Reviewer user was not found.", ResultErrorKind.Unauthorized);
        }

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        return decision == RegistrationRequestDecision.Rejected
            ? await RejectRegistrationRequestAsync(
                registrationRequest,
                reviewerUserId,
                request.RejectionReason!.Trim(),
                utcNow,
                cancellationToken)
            : await ApproveRegistrationRequestAsync(
                registrationRequest,
                reviewerUserId,
                utcNow,
                cancellationToken);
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
            .FirstOrDefaultAsync(item => item.Id == institutionId, cancellationToken);

        if (institution is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        institution.Status = targetStatus;
        await dbContext.SaveChangesAsync(cancellationToken);

        roleResolutionService.EvictInstitution(institutionId);

        return Result.Success();
    }

    private static Result? ValidateReviewReason(
        RegistrationRequestDecision decision,
        string? rejectionReason) =>
        decision switch
        {
            RegistrationRequestDecision.Rejected when string.IsNullOrWhiteSpace(rejectionReason) =>
                Result.Failure(
                    "A rejection reason is required when rejecting a registration request.",
                    ResultErrorKind.Validation),

            RegistrationRequestDecision.Approved when !string.IsNullOrWhiteSpace(rejectionReason) =>
                Result.Failure(
                    "Rejection reason must not be provided when approving a registration request.",
                    ResultErrorKind.Validation),

            _ => null
        };

    private async Task<Result> RejectRegistrationRequestAsync(
        InstitutionRegistrationRequest registrationRequest,
        Guid reviewerUserId,
        string rejectionReason,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        registrationRequest.Status = InstitutionRegistrationRequestStatus.Rejected;
        registrationRequest.ReviewedAt = utcNow;
        registrationRequest.ReviewedByUserId = reviewerUserId;
        registrationRequest.RejectionReason = rejectionReason;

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

    private async Task<Result> ApproveRegistrationRequestAsync(
        InstitutionRegistrationRequest registrationRequest,
        Guid reviewerUserId,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        registrationRequest.Status = InstitutionRegistrationRequestStatus.Approved;
        registrationRequest.ReviewedAt = utcNow;
        registrationRequest.ReviewedByUserId = reviewerUserId;
        registrationRequest.RejectionReason = null;

        Result<ProvisionedInstitutionResult> provisionResult;
        try
        {
            provisionResult = await provisioningService.ProvisionAsync(
                new ProvisionInstitutionCommand(
                    registrationRequest.InstitutionName,
                    registrationRequest.InstitutionType,
                    registrationRequest.Address,
                    registrationRequest.TimeZoneId,
                    registrationRequest.ContactEmail,
                    registrationRequest.ContactFirstName,
                    registrationRequest.ContactLastName,
                    registrationRequest.GovernmentId,
                    registrationRequest.DateOfBirth,
                    registrationRequest.Gender,
                    registrationRequest.PhoneNumber),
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
}
