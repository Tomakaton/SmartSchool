using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Services.Institutions;

/// <inheritdoc />
public sealed class InstitutionRegistrationService(
    ApplicationDbContext dbContext,
    TimeProvider? timeProvider = null) : IInstitutionRegistrationService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<InstitutionRegistrationRequestResponse>> SubmitRequestAsync(
        SubmitInstitutionRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        var institutionName = request.InstitutionName.Trim();
        var institutionType = request.InstitutionType.Trim();
        var timeZoneId = request.TimeZoneId.Trim();
        var contactEmail = request.ContactEmail.Trim().ToLowerInvariant();
        var contactFirstName = request.ContactFirstName.Trim();
        var contactLastName = request.ContactLastName.Trim();

        if (string.IsNullOrEmpty(institutionName)
            || string.IsNullOrEmpty(institutionType)
            || string.IsNullOrEmpty(timeZoneId)
            || string.IsNullOrEmpty(contactEmail)
            || string.IsNullOrEmpty(contactFirstName)
            || string.IsNullOrEmpty(contactLastName))
        {
            return Result<InstitutionRegistrationRequestResponse>.Failure(
                "All required institution and contact fields must be provided.",
                ResultErrorKind.Validation);
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _))
        {
            return Result<InstitutionRegistrationRequestResponse>.Failure(
                $"Unknown time zone '{timeZoneId}'.",
                ResultErrorKind.Validation);
        }

        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        if (request.DateOfBirth is { } dateOfBirth && dateOfBirth > DateOnly.FromDateTime(utcNow))
        {
            return Result<InstitutionRegistrationRequestResponse>.Failure(
                "Date of birth cannot be in the future.",
                ResultErrorKind.Validation);
        }

        var registrationRequest = new InstitutionRegistrationRequest
        {
            InstitutionName = institutionName,
            InstitutionType = institutionType,
            Address = NormalizeOptional(request.Address),
            TimeZoneId = timeZoneId,
            ContactEmail = contactEmail,
            ContactFirstName = contactFirstName,
            ContactLastName = contactLastName,
            GovernmentId = NormalizeOptional(request.GovernmentId),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            PhoneNumber = NormalizeOptional(request.PhoneNumber),
            Status = InstitutionRegistrationRequestStatus.Pending,
            SubmittedAt = utcNow
        };

        dbContext.InstitutionRegistrationRequests.Add(registrationRequest);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<InstitutionRegistrationRequestResponse>.Success(
            new InstitutionRegistrationRequestResponse(
                registrationRequest.Id,
                registrationRequest.InstitutionName,
                registrationRequest.InstitutionType,
                registrationRequest.Address,
                registrationRequest.TimeZoneId,
                registrationRequest.ContactEmail,
                registrationRequest.ContactFirstName,
                registrationRequest.ContactLastName,
                registrationRequest.Status,
                registrationRequest.SubmittedAt));
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
