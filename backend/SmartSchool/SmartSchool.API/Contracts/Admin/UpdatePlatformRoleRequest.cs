using System.Text.Json.Serialization;

namespace SmartSchool.API.Contracts.Admin;

public sealed record UpdatePlatformRoleRequest(
    [property: JsonRequired] string? Role);
