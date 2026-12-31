using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.People;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Services.People;

/// <inheritdoc />
public sealed class InstitutionUserService(
    ApplicationDbContext dbContext,
    IRoleResolutionService roleResolutionService,
    TimeProvider? timeProvider = null) : IInstitutionUserService
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<UserLookupResponse>> LookupUserAsync(
        Guid institutionId,
        string? identifier,
        CancellationToken cancellationToken = default)
    {
        var trimmed = identifier?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return Result<UserLookupResponse>.Failure(
                "Lookup identifier is required.",
                ResultErrorKind.Validation);
        }

        var normalizedEmail = trimmed.ToLowerInvariant();
        var user = await dbContext.FindUserByEmailAsync(
            normalizedEmail,
            asNoTracking: true,
            includeUserInfo: true,
            cancellationToken: cancellationToken);

        user ??= await dbContext.Users
            .AsNoTracking()
            .Include(candidate => candidate.UserInfo)
            .FirstOrDefaultAsync(
                candidate => candidate.UserInfo != null && candidate.UserInfo.GovernmentId == trimmed,
                cancellationToken);

        if (user is null)
        {
            return Result<UserLookupResponse>.Success(new UserLookupResponse(false));
        }

        return Result<UserLookupResponse>.Success(new UserLookupResponse(
            true,
            user.Id,
            user.UserInfo?.FirstName,
            user.UserInfo?.LastName,
            user.Email));
    }

    /// <inheritdoc />
    public async Task<Result<ProvisionUserResponse>> ProvisionUserAsync(
        Guid institutionId,
        ProvisionUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<ProvisionUserResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var (normalized, validationError) = ValidateAndNormalizeProvisionRequest(request, today.Value);
        if (validationError is not null)
        {
            return Result<ProvisionUserResponse>.Failure(validationError.Error!, validationError.ErrorKind);
        }

        var roleEntity = await dbContext.Roles
            .AsNoTracking()
            .FirstOrDefaultAsync(role => role.Name == normalized!.Role && role.IsActive, cancellationToken)
            ?? throw new InvalidOperationException($"Seeded active role '{normalized!.Role}' is missing.");

        var stageResult = await StageProvisionUserAsync(
            institutionId,
            normalized!,
            roleEntity.Id,
            today.Value,
            cancellationToken);

        if (!stageResult.Succeeded)
        {
            return Result<ProvisionUserResponse>.Failure(stageResult.Error!, stageResult.ErrorKind);
        }

        var staged = stageResult.Value!;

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
            return Result<ProvisionUserResponse>.Failure(
                "A concurrent update conflicted with this user or role assignment.",
                ResultErrorKind.Conflict);
        }

        roleResolutionService.EvictUserRoles(staged.User.Id, institutionId);

        return Result<ProvisionUserResponse>.Success(new ProvisionUserResponse(
            staged.User.Id,
            staged.User.Email,
            normalized!.Role,
            staged.Status));
    }

    /// <inheritdoc />
    public async Task<Result<BatchProvisionUsersResponse>> ProvisionUsersBatchAsync(
        Guid institutionId,
        BatchProvisionUsersRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Users is null || request.Users.Count == 0)
        {
            return Result<BatchProvisionUsersResponse>.Failure(
                "At least one user must be provided.",
                ResultErrorKind.Validation);
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<BatchProvisionUsersResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var rolesByName = await dbContext.Roles
            .AsNoTracking()
            .Where(role => role.IsActive && RoleNames.TenantRoles.Contains(role.Name))
            .ToDictionaryAsync(role => role.Name, role => role.Id, StringComparer.Ordinal, cancellationToken);

        var createdCount = 0;
        var linkedCount = 0;
        var failures = new List<BatchProvisionUserFailure>();
        var seenPairs = new HashSet<(string Email, string Role)>();
        var evictedUserIds = new HashSet<Guid>();

        foreach (var item in request.Users)
        {
            var rawEmail = item.Email?.Trim() ?? string.Empty;
            var (normalized, validationError) = ValidateAndNormalizeProvisionRequest(item, today.Value);
            if (validationError is not null)
            {
                failures.Add(new BatchProvisionUserFailure(rawEmail, validationError.Error!));
                continue;
            }

            if (!seenPairs.Add((normalized!.Email, normalized.Role)))
            {
                failures.Add(new BatchProvisionUserFailure(
                    normalized.Email,
                    $"Duplicate provisioning entry for role '{normalized.Role}' in this batch."));
                continue;
            }

            if (!rolesByName.TryGetValue(normalized.Role, out var roleId))
            {
                failures.Add(new BatchProvisionUserFailure(
                    normalized.Email,
                    $"Role '{normalized.Role}' is not available."));
                continue;
            }

            var stageResult = await StageProvisionUserAsync(
                institutionId,
                normalized,
                roleId,
                today.Value,
                cancellationToken);

            if (!stageResult.Succeeded)
            {
                failures.Add(new BatchProvisionUserFailure(normalized.Email, stageResult.Error!));
                continue;
            }

            var staged = stageResult.Value!;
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
                failures.Add(new BatchProvisionUserFailure(
                    normalized.Email,
                    "A concurrent update conflicted with this user or role assignment."));
                continue;
            }

            if (staged.Status == UserProvisioningStatus.PendingActivation)
            {
                createdCount++;
            }
            else
            {
                linkedCount++;
            }

            evictedUserIds.Add(staged.User.Id);
        }

        foreach (var userId in evictedUserIds)
        {
            roleResolutionService.EvictUserRoles(userId, institutionId);
        }

        return Result<BatchProvisionUsersResponse>.Success(
            new BatchProvisionUsersResponse(createdCount, linkedCount, failures));
    }

    private async Task<Result<StagedProvision>> StageProvisionUserAsync(
        Guid institutionId,
        NormalizedProvisionInput input,
        long roleId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var user = await dbContext.FindUserByEmailAsync(
            input.Email,
            includeUserInfo: true,
            cancellationToken: cancellationToken);

        var status = UserProvisioningStatus.Linked;
        if (user is null)
        {
            status = UserProvisioningStatus.PendingActivation;
            user = new User
            {
                Email = input.Email,
                PasswordHash = string.Empty,
                IsActivated = false,
                DateCreated = _timeProvider.GetUtcNow().UtcDateTime
            };
            dbContext.Users.Add(user);
        }
        else
        {
            var openAssignments = await dbContext.RoleAssignments
                .Where(assignment =>
                    assignment.UserId == user.Id
                    && assignment.RoleId == roleId
                    && assignment.InstitutionId == institutionId
                    && (assignment.ValidTo == null || assignment.ValidTo >= today))
                .ToListAsync(cancellationToken);

            if (openAssignments.Any(assignment => assignment.ValidFrom <= today))
            {
                return Result<StagedProvision>.Failure(
                    $"User already holds the '{input.Role}' role in this institution.",
                    ResultErrorKind.Conflict);
            }

            foreach (var futureOpen in openAssignments.Where(assignment =>
                         assignment.ValidFrom > today && assignment.ValidTo == null))
            {
                dbContext.RoleAssignments.Remove(futureOpen);
            }
        }

        if (user.UserInfo is null)
        {
            var userInfo = new UserInfo
            {
                UserId = user.Id,
                User = user,
                FirstName = input.FirstName,
                LastName = input.LastName,
                GovernmentId = input.GovernmentId,
                DateOfBirth = input.DateOfBirth,
                Gender = input.Gender,
                PhoneNumber = input.PhoneNumber
            };
            user.UserInfo = userInfo;
            dbContext.UserInfos.Add(userInfo);
        }

        dbContext.RoleAssignments.Add(new RoleAssignment
        {
            UserId = user.Id,
            RoleId = roleId,
            InstitutionId = institutionId,
            ValidFrom = today
        });

        return Result<StagedProvision>.Success(new StagedProvision(user, status));
    }

    private static (NormalizedProvisionInput? Input, Result? Error) ValidateAndNormalizeProvisionRequest(
        ProvisionUserRequest request,
        DateOnly today)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        var firstName = request.FirstName?.Trim() ?? string.Empty;
        var lastName = request.LastName?.Trim() ?? string.Empty;
        var role = request.Role?.Trim().ToUpperInvariant() ?? string.Empty;

        if (string.IsNullOrEmpty(email) || !EmailValidator.IsValid(email))
        {
            return (null, Result.Failure("A valid email address is required.", ResultErrorKind.Validation));
        }

        if (string.IsNullOrEmpty(firstName) || string.IsNullOrEmpty(lastName))
        {
            return (null, Result.Failure("First name and last name are required.", ResultErrorKind.Validation));
        }

        if (!RoleNames.IsTenantRole(role))
        {
            return (null, Result.Failure(
                $"Role '{role}' cannot be assigned within an institution.",
                ResultErrorKind.Validation));
        }

        if (request.DateOfBirth is { } dob && dob > today)
        {
            return (null, Result.Failure("Date of birth cannot be in the future.", ResultErrorKind.Validation));
        }

        return (new NormalizedProvisionInput(
            email,
            firstName,
            lastName,
            role,
            NormalizeOptional(request.GovernmentId),
            request.DateOfBirth,
            request.Gender,
            NormalizeOptional(request.PhoneNumber)), null);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record NormalizedProvisionInput(
        string Email,
        string FirstName,
        string LastName,
        string Role,
        string? GovernmentId,
        DateOnly? DateOfBirth,
        Gender? Gender,
        string? PhoneNumber);

    private sealed record StagedProvision(User User, UserProvisioningStatus Status);
}
