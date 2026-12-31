using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.People;

public sealed record BatchMagicLinkRequest(
    [param: Required] IReadOnlyList<Guid> UserIds);

public sealed record BatchMagicLinkResponse(
    int SentCount,
    int FailedCount);
