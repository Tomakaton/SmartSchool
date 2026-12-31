using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.People;

public sealed record BatchProvisionUsersRequest(
    [param: Required] IReadOnlyList<ProvisionUserRequest> Users);

public sealed record BatchProvisionUserFailure(
    string Email,
    string Reason);

public sealed record BatchProvisionUsersResponse(
    int Created,
    int Linked,
    IReadOnlyList<BatchProvisionUserFailure> Failed);
