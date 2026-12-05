using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Auth;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Services.Institutions;

/// <inheritdoc />
public sealed class InstitutionProvisioningService(
    ApplicationDbContext dbContext,
    IVerificationTokenService verificationTokenService,
    IAuthEmailSender emailSender,
    IRoleResolutionService roleResolutionService,
    TimeProvider? timeProvider = null) : IInstitutionProvisioningService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<ProvisionedInstitutionResult>> ProvisionAsync(
        ProvisionInstitutionCommand command,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var (normalized, validationError) = ValidateAndNormalize(command, utcNow);
        if (validationError is not null)
        {
            return validationError;
        }

        var input = normalized!;
        var institutionToday = RoleResolutionService.GetInstitutionToday(_timeProvider, input.TimeZoneId);
        var ownsTransaction = dbContext.Database.IsRelational()
            && dbContext.Database.CurrentTransaction is null;

        await using IDbContextTransaction? transaction = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var institutionAdminRole = await dbContext.Roles
            .AsNoTracking()
            .FirstOrDefaultAsync(role => role.Name == RoleNames.InstitutionAdmin && role.IsActive, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Seeded active role '{RoleNames.InstitutionAdmin}' is missing.");

        var adminUser = await GetOrCreateAdminUserAsync(input, utcNow, cancellationToken);
        var institution = CreateInstitutionWithAdminRole(
            input,
            adminUser,
            institutionAdminRole.Id,
            utcNow,
            institutionToday);

        IssuedVerificationToken? magicLink = null;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            if (!adminUser.IsActivated)
            {
                magicLink = await verificationTokenService.IssueAsync(
                    adminUser.Id,
                    VerificationTokenType.MagicLink,
                    cancellationToken);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            return Result<ProvisionedInstitutionResult>.Failure(
                "A concurrent modification prevented provisioning the institution.",
                ResultErrorKind.Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            dbContext.ChangeTracker.Clear();
            return Result<ProvisionedInstitutionResult>.Failure(
                "A concurrent provisioning request conflicted with existing user records.",
                ResultErrorKind.Conflict);
        }

        roleResolutionService.EvictUserRoles(adminUser.Id, institution.Id);

        if (magicLink is not null)
        {
            await emailSender.SendMagicLinkAsync(
                adminUser.Email,
                magicLink.RawToken,
                magicLink.ExpiresAt,
                cancellationToken);
        }

        return Result<ProvisionedInstitutionResult>.Success(new ProvisionedInstitutionResult(
            institution.Id,
            institution.Name,
            institution.Status,
            adminUser.Id));
    }

    private static (NormalizedProvisioningInput? Input, Result<ProvisionedInstitutionResult>? Error) ValidateAndNormalize(
        ProvisionInstitutionCommand command,
        DateTime utcNow)
    {
        var institutionName = command.InstitutionName.Trim();
        var institutionType = command.InstitutionType.Trim();
        var timeZoneId = command.TimeZoneId.Trim();
        var adminEmail = command.AdminEmail.Trim().ToLowerInvariant();
        var adminFirstName = command.AdminFirstName.Trim();
        var adminLastName = command.AdminLastName.Trim();

        if (string.IsNullOrEmpty(institutionName)
            || string.IsNullOrEmpty(institutionType)
            || string.IsNullOrEmpty(timeZoneId)
            || string.IsNullOrEmpty(adminEmail)
            || string.IsNullOrEmpty(adminFirstName)
            || string.IsNullOrEmpty(adminLastName))
        {
            return (null, Result<ProvisionedInstitutionResult>.Failure(
                "All required institution and initial admin fields must be provided."));
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _))
        {
            return (null, Result<ProvisionedInstitutionResult>.Failure(
                $"Unknown time zone '{timeZoneId}'."));
        }

        if (command.DateOfBirth is { } dateOfBirth && dateOfBirth > DateOnly.FromDateTime(utcNow))
        {
            return (null, Result<ProvisionedInstitutionResult>.Failure(
                "Date of birth cannot be in the future.",
                ResultErrorKind.Validation));
        }

        var input = new NormalizedProvisioningInput(
            institutionName,
            institutionType,
            NormalizeOptional(command.Address),
            timeZoneId,
            adminEmail,
            adminFirstName,
            adminLastName,
            NormalizeOptional(command.GovernmentId),
            command.DateOfBirth,
            command.Gender,
            NormalizeOptional(command.PhoneNumber));

        return (input, null);
    }

    private async Task<User> GetOrCreateAdminUserAsync(
        NormalizedProvisioningInput input,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var adminUser = await dbContext.FindUserByEmailAsync(
            input.AdminEmail,
            includeUserInfo: true,
            cancellationToken: cancellationToken);

        if (adminUser is null)
        {
            adminUser = new User
            {
                Email = input.AdminEmail,
                PasswordHash = string.Empty,
                IsActivated = false,
                DateCreated = utcNow
            };
            dbContext.Users.Add(adminUser);
        }

        if (adminUser.UserInfo is null)
        {
            var profile = new UserInfo
            {
                UserId = adminUser.Id,
                User = adminUser,
                FirstName = input.AdminFirstName,
                LastName = input.AdminLastName,
                GovernmentId = input.GovernmentId,
                DateOfBirth = input.DateOfBirth,
                Gender = input.Gender,
                PhoneNumber = input.PhoneNumber
            };
            adminUser.UserInfo = profile;
            dbContext.UserInfos.Add(profile);
        }

        return adminUser;
    }

    private Institution CreateInstitutionWithAdminRole(
        NormalizedProvisioningInput input,
        User adminUser,
        long institutionAdminRoleId,
        DateTime utcNow,
        DateOnly institutionToday)
    {
        var institution = new Institution
        {
            Name = input.InstitutionName,
            Type = input.InstitutionType,
            Address = input.Address,
            TimeZoneId = input.TimeZoneId,
            Status = InstitutionStatus.Active,
            DateCreated = utcNow
        };
        dbContext.Institutions.Add(institution);

        dbContext.RoleAssignments.Add(new RoleAssignment
        {
            UserId = adminUser.Id,
            RoleId = institutionAdminRoleId,
            InstitutionId = institution.Id,
            ValidFrom = institutionToday
        });

        return institution;
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record NormalizedProvisioningInput(
        string InstitutionName,
        string InstitutionType,
        string? Address,
        string TimeZoneId,
        string AdminEmail,
        string AdminFirstName,
        string AdminLastName,
        string? GovernmentId,
        DateOnly? DateOfBirth,
        Gender? Gender,
        string? PhoneNumber);
}
