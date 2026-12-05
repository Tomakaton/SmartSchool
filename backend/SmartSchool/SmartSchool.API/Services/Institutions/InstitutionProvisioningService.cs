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
            return Result<ProvisionedInstitutionResult>.Failure(
                "All required institution and initial admin fields must be provided.");
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _))
        {
            return Result<ProvisionedInstitutionResult>.Failure(
                $"Unknown time zone '{timeZoneId}'.");
        }

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        if (command.DateOfBirth is { } dateOfBirth && dateOfBirth > DateOnly.FromDateTime(utcNow))
        {
            return Result<ProvisionedInstitutionResult>.Failure(
                "Date of birth cannot be in the future.",
                ResultErrorKind.Validation);
        }

        var institutionToday = RoleResolutionService.GetInstitutionToday(_timeProvider, timeZoneId);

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

        var user = await FindUserWithInfoByEmailAsync(adminEmail, cancellationToken);
        if (user is null)
        {
            user = new User
            {
                Email = adminEmail,
                PasswordHash = string.Empty,
                IsActivated = false,
                DateCreated = utcNow
            };
            dbContext.Users.Add(user);
        }

        if (user.UserInfo is null)
        {
            var profile = new UserInfo
            {
                UserId = user.Id,
                User = user,
                FirstName = adminFirstName,
                LastName = adminLastName,
                GovernmentId = NormalizeOptional(command.GovernmentId),
                DateOfBirth = command.DateOfBirth,
                Gender = command.Gender,
                PhoneNumber = NormalizeOptional(command.PhoneNumber)
            };
            user.UserInfo = profile;
            dbContext.UserInfos.Add(profile);
        }

        var institution = new Institution
        {
            Name = institutionName,
            Type = institutionType,
            Address = NormalizeOptional(command.Address),
            TimeZoneId = timeZoneId,
            Status = InstitutionStatus.Active,
            DateCreated = utcNow
        };
        dbContext.Institutions.Add(institution);

        dbContext.RoleAssignments.Add(new RoleAssignment
        {
            UserId = user.Id,
            RoleId = institutionAdminRole.Id,
            InstitutionId = institution.Id,
            ValidFrom = institutionToday
        });

        IssuedVerificationToken? magicLink = null;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            if (!user.IsActivated)
            {
                magicLink = await verificationTokenService.IssueAsync(
                    user.Id,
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

        roleResolutionService.EvictUserRoles(user.Id, institution.Id);

        if (magicLink is not null)
        {
            await emailSender.SendMagicLinkAsync(
                user.Email,
                magicLink.RawToken,
                magicLink.ExpiresAt,
                cancellationToken);
        }

        return Result<ProvisionedInstitutionResult>.Success(new ProvisionedInstitutionResult(
            institution.Id,
            institution.Name,
            institution.Status,
            user.Id));
    }

    private Task<User?> FindUserWithInfoByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        var query = dbContext.Users.Include(user => user.UserInfo);

        // PostgreSQL stores Email as citext, so direct equality uses IX_Users_Email case-insensitively.
        // EF InMemory does not support citext, so unit tests fall back to ToLower().
        return dbContext.Database.IsNpgsql()
            ? query.FirstOrDefaultAsync(user => user.Email == normalizedEmail, cancellationToken)
            : query.FirstOrDefaultAsync(user => user.Email.ToLower() == normalizedEmail, cancellationToken);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
