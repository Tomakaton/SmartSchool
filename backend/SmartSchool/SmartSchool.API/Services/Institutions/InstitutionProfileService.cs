using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Data;

namespace SmartSchool.API.Services.Institutions;

/// <inheritdoc />
public sealed class InstitutionProfileService(ApplicationDbContext dbContext) : IInstitutionProfileService
{
    /// <inheritdoc />
    public async Task<Result<InstitutionProfileResponse>> GetProfileAsync(
        Guid institutionId,
        CancellationToken cancellationToken = default)
    {
        var profile = await dbContext.Institutions
            .AsNoTracking()
            .Where(institution => institution.Id == institutionId)
            .Select(institution => new InstitutionProfileResponse(
                institution.Id,
                institution.Name,
                institution.Type,
                institution.Address,
                institution.Status,
                institution.TimeZoneId,
                institution.DateCreated))
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            return Result<InstitutionProfileResponse>.Failure(
                "Institution was not found.",
                ResultErrorKind.NotFound);
        }

        return Result<InstitutionProfileResponse>.Success(profile);
    }
}
