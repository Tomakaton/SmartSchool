using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.People;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Auth;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Services.People;

/// <inheritdoc />
public sealed class InstitutionUserService(
    ApplicationDbContext dbContext,
    IRoleResolutionService roleResolutionService,
    IVerificationTokenService verificationTokenService,
    IAuthEmailSender emailSender,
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

    /// <inheritdoc />
    public async Task<Result> UpdateUserProfileAsync(
        Guid institutionId,
        Guid userId,
        UpdateInstitutionUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var firstName = request.FirstName?.Trim() ?? string.Empty;
        var lastName = request.LastName?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(firstName) || string.IsNullOrEmpty(lastName))
        {
            return Result.Failure("First name and last name are required.", ResultErrorKind.Validation);
        }

        if (request.DateOfBirth is { } dob && dob > today.Value)
        {
            return Result.Failure("Date of birth cannot be in the future.", ResultErrorKind.Validation);
        }

        var hasActiveMembership = await dbContext.RoleAssignments
            .AsNoTracking()
            .AnyAsync(
                assignment =>
                    assignment.UserId == userId
                    && assignment.InstitutionId == institutionId
                    && assignment.Role.IsActive
                    && assignment.ValidFrom <= today.Value
                    && (assignment.ValidTo == null || assignment.ValidTo >= today.Value),
                cancellationToken);

        if (!hasActiveMembership)
        {
            return Result.Failure("User was not found in this institution.", ResultErrorKind.NotFound);
        }

        var user = await dbContext.Users
            .Include(candidate => candidate.UserInfo)
            .FirstOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);

        if (user is null)
        {
            return Result.Failure("User was not found in this institution.", ResultErrorKind.NotFound);
        }

        if (user.UserInfo is null)
        {
            user.UserInfo = new UserInfo
            {
                UserId = user.Id,
                User = user,
                FirstName = firstName,
                LastName = lastName,
                PhoneNumber = NormalizeOptional(request.PhoneNumber),
                DateOfBirth = request.DateOfBirth,
                Gender = request.Gender
            };
            dbContext.UserInfos.Add(user.UserInfo);
        }
        else
        {
            user.UserInfo.FirstName = firstName;
            user.UserInfo.LastName = lastName;
            user.UserInfo.PhoneNumber = NormalizeOptional(request.PhoneNumber);
            user.UserInfo.DateOfBirth = request.DateOfBirth;
            user.UserInfo.Gender = request.Gender;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> RemoveUserRoleAsync(
        Guid institutionId,
        Guid callerUserId,
        Guid targetUserId,
        string roleName,
        CancellationToken cancellationToken = default)
    {
        var normalizedRole = roleName?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!RoleNames.IsTenantRole(normalizedRole))
        {
            return Result.Failure(
                $"Role '{normalizedRole}' cannot be removed via an institution route.",
                ResultErrorKind.Validation);
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var openAssignments = await dbContext.RoleAssignments
            .Where(assignment =>
                assignment.UserId == targetUserId
                && assignment.InstitutionId == institutionId
                && assignment.Role.Name == normalizedRole
                && (assignment.ValidTo == null || assignment.ValidTo >= today.Value))
            .ToListAsync(cancellationToken);

        var hasActiveAssignment = openAssignments.Any(assignment => assignment.ValidFrom <= today.Value);
        if (!hasActiveAssignment)
        {
            return Result.Failure(
                $"User does not hold an active '{normalizedRole}' role in this institution.",
                ResultErrorKind.NotFound);
        }

        if (normalizedRole == RoleNames.InstitutionAdmin)
        {
            if (callerUserId == targetUserId)
            {
                return Result.Failure(
                    "You cannot remove your own institution administrator role.",
                    ResultErrorKind.Validation);
            }

            var hasOtherActiveAdmin = await dbContext.RoleAssignments
                .AsNoTracking()
                .AnyAsync(
                    assignment =>
                        assignment.InstitutionId == institutionId
                        && assignment.UserId != targetUserId
                        && assignment.Role.Name == RoleNames.InstitutionAdmin
                        && assignment.Role.IsActive
                        && assignment.ValidFrom <= today.Value
                        && (assignment.ValidTo == null || assignment.ValidTo >= today.Value),
                    cancellationToken);

            if (!hasOtherActiveAdmin)
            {
                return Result.Failure(
                    "Cannot remove the last active institution administrator.",
                    ResultErrorKind.Conflict);
            }
        }

        foreach (var assignment in openAssignments)
        {
            if (assignment.ValidFrom < today.Value)
            {
                assignment.ValidTo = today.Value.AddDays(-1);
            }
            else
            {
                dbContext.RoleAssignments.Remove(assignment);
            }
        }

        await CascadeRoleRemovalAsync(institutionId, targetUserId, normalizedRole, today.Value, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        roleResolutionService.EvictUserRoles(targetUserId, institutionId);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<PagedResponse<InstitutionStudentSummaryResponse>> GetStudentsAsync(
        Guid institutionId,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return new PagedResponse<InstitutionStudentSummaryResponse>(0, []);
        }

        var pagedPeople = await GetActivePeopleByRoleAsync(
            institutionId,
            RoleNames.Student,
            page,
            limit,
            cancellationToken);

        if (pagedPeople.Items.Count == 0)
        {
            return new PagedResponse<InstitutionStudentSummaryResponse>(pagedPeople.Total, []);
        }

        var studentIds = pagedPeople.Items.Select(person => person.Id).ToList();
        var homeroomNames = await dbContext.HomeroomAssignments
            .AsNoTracking()
            .Where(assignment =>
                studentIds.Contains(assignment.StudentUserId)
                && assignment.Homeroom.AcademicYear.InstitutionId == institutionId
                && assignment.Homeroom.AcademicYear.IsCurrent
                && assignment.AssignedFrom <= today.Value
                && (assignment.AssignedTo == null || assignment.AssignedTo >= today.Value))
            .Select(assignment => new { assignment.StudentUserId, assignment.Homeroom.Name })
            .ToListAsync(cancellationToken);

        var homeroomByStudentId = homeroomNames
            .GroupBy(entry => entry.StudentUserId)
            .ToDictionary(group => group.Key, group => group.First().Name);

        var items = pagedPeople.Items
            .Select(person => new InstitutionStudentSummaryResponse(
                person.Id,
                person.FirstName,
                person.LastName,
                homeroomByStudentId.GetValueOrDefault(person.Id)))
            .ToList();

        return new PagedResponse<InstitutionStudentSummaryResponse>(pagedPeople.Total, items);
    }

    /// <inheritdoc />
    public Task<PagedResponse<InstitutionPersonSummaryResponse>> GetTeachersAsync(
        Guid institutionId,
        int page,
        int limit,
        CancellationToken cancellationToken = default) =>
        GetActivePeopleByRoleAsync(institutionId, RoleNames.Teacher, page, limit, cancellationToken);

    /// <inheritdoc />
    public Task<PagedResponse<InstitutionPersonSummaryResponse>> GetParentsAsync(
        Guid institutionId,
        int page,
        int limit,
        CancellationToken cancellationToken = default) =>
        GetActivePeopleByRoleAsync(institutionId, RoleNames.Parent, page, limit, cancellationToken);

    /// <inheritdoc />
    public async Task<Result> SendMagicLinkAsync(
        Guid institutionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var user = await dbContext.Users
            .AsNoTracking()
            .Where(candidate =>
                candidate.Id == userId
                && candidate.RoleAssignments.Any(assignment =>
                    assignment.InstitutionId == institutionId
                    && assignment.Role.IsActive
                    && assignment.ValidFrom <= today.Value
                    && (assignment.ValidTo == null || assignment.ValidTo >= today.Value)))
            .Select(candidate => new { candidate.Id, candidate.Email, candidate.IsActivated })
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            return Result.Failure("User was not found in this institution.", ResultErrorKind.NotFound);
        }

        if (user.IsActivated)
        {
            return Result.Failure("User account is already activated.", ResultErrorKind.Conflict);
        }

        var issued = await verificationTokenService.IssueAsync(
            user.Id,
            VerificationTokenType.MagicLink,
            cancellationToken);

        await emailSender.SendMagicLinkAsync(user.Email, issued.RawToken, issued.ExpiresAt, cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<BatchMagicLinkResponse>> SendBatchMagicLinksAsync(
        Guid institutionId,
        BatchMagicLinkRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserIds is null || request.UserIds.Count == 0)
        {
            return Result<BatchMagicLinkResponse>.Failure(
                "At least one user ID must be provided.",
                ResultErrorKind.Validation);
        }

        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return Result<BatchMagicLinkResponse>.Failure("Institution was not found.", ResultErrorKind.NotFound);
        }

        var distinctIds = request.UserIds.Distinct().ToList();
        var membersById = await dbContext.Users
            .AsNoTracking()
            .Where(candidate =>
                distinctIds.Contains(candidate.Id)
                && candidate.RoleAssignments.Any(assignment =>
                    assignment.InstitutionId == institutionId
                    && assignment.Role.IsActive
                    && assignment.ValidFrom <= today.Value
                    && (assignment.ValidTo == null || assignment.ValidTo >= today.Value)))
            .Select(candidate => new { candidate.Id, candidate.Email, candidate.IsActivated })
            .ToDictionaryAsync(candidate => candidate.Id, cancellationToken);

        var sentCount = 0;
        var failedCount = 0;

        foreach (var userId in distinctIds)
        {
            if (!membersById.TryGetValue(userId, out var user) || user.IsActivated)
            {
                failedCount++;
                continue;
            }

            var issued = await verificationTokenService.IssueAsync(
                user.Id,
                VerificationTokenType.MagicLink,
                cancellationToken);

            await emailSender.SendMagicLinkAsync(user.Email, issued.RawToken, issued.ExpiresAt, cancellationToken);
            sentCount++;
        }

        return Result<BatchMagicLinkResponse>.Success(new BatchMagicLinkResponse(sentCount, failedCount));
    }

    private async Task<PagedResponse<InstitutionPersonSummaryResponse>> GetActivePeopleByRoleAsync(
        Guid institutionId,
        string roleName,
        int page,
        int limit,
        CancellationToken cancellationToken)
    {
        var today = await dbContext.GetInstitutionTodayAsync(institutionId, _timeProvider, cancellationToken);
        if (today is null)
        {
            return new PagedResponse<InstitutionPersonSummaryResponse>(0, []);
        }

        var query = dbContext.Users
            .AsNoTracking()
            .Where(user => user.RoleAssignments.Any(assignment =>
                assignment.InstitutionId == institutionId
                && assignment.Role.Name == roleName
                && assignment.Role.IsActive
                && assignment.ValidFrom <= today.Value
                && (assignment.ValidTo == null || assignment.ValidTo >= today.Value)));

        var total = await query.CountAsync(cancellationToken);
        if (!PaginationDefaults.TryGetOffset(page, limit, total, out var offset, out var normalizedLimit))
        {
            return new PagedResponse<InstitutionPersonSummaryResponse>(total, []);
        }

        var items = await query
            .OrderBy(user => user.UserInfo != null ? user.UserInfo.LastName : string.Empty)
            .ThenBy(user => user.UserInfo != null ? user.UserInfo.FirstName : string.Empty)
            .ThenBy(user => user.Id)
            .Skip(offset)
            .Take(normalizedLimit)
            .Select(user => new InstitutionPersonSummaryResponse(
                user.Id,
                user.UserInfo != null ? user.UserInfo.FirstName : string.Empty,
                user.UserInfo != null ? user.UserInfo.LastName : string.Empty))
            .ToListAsync(cancellationToken);

        return new PagedResponse<InstitutionPersonSummaryResponse>(total, items);
    }

    private async Task CascadeRoleRemovalAsync(
        Guid institutionId,
        Guid userId,
        string roleName,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (roleName == RoleNames.Student)
        {
            var openHomeroomAssignments = await dbContext.HomeroomAssignments
                .Where(assignment =>
                    assignment.StudentUserId == userId
                    && assignment.Homeroom.AcademicYear.InstitutionId == institutionId
                    && (assignment.AssignedTo == null || assignment.AssignedTo >= today))
                .ToListAsync(cancellationToken);

            foreach (var assignment in openHomeroomAssignments)
            {
                if (assignment.AssignedFrom < today)
                {
                    assignment.AssignedTo = today.AddDays(-1);
                }
                else
                {
                    dbContext.HomeroomAssignments.Remove(assignment);
                }
            }

            var openEnrollments = await dbContext.Enrollments
                .Where(enrollment =>
                    enrollment.StudentUserId == userId
                    && enrollment.CourseOffering.InstitutionId == institutionId
                    && (enrollment.EnrolledTo == null || enrollment.EnrolledTo >= today))
                .ToListAsync(cancellationToken);

            foreach (var enrollment in openEnrollments)
            {
                if (enrollment.EnrolledFrom < today)
                {
                    enrollment.EnrolledTo = today.AddDays(-1);
                    enrollment.Status = EnrollmentStatus.Ended;
                }
                else
                {
                    dbContext.Enrollments.Remove(enrollment);
                }
            }
        }
        else if (roleName == RoleNames.Teacher)
        {
            var openInstructorAssignments = await dbContext.CourseInstructors
                .Where(assignment =>
                    assignment.InstructorUserId == userId
                    && assignment.CourseOffering.InstitutionId == institutionId
                    && (assignment.ValidTo == null || assignment.ValidTo >= today))
                .ToListAsync(cancellationToken);

            foreach (var assignment in openInstructorAssignments)
            {
                if (assignment.ValidFrom is null || assignment.ValidFrom < today)
                {
                    assignment.ValidTo = today.AddDays(-1);
                }
                else
                {
                    dbContext.CourseInstructors.Remove(assignment);
                }
            }
        }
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
