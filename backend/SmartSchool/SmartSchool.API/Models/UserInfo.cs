using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Models;

/// <summary>
/// Personal profile information linked 1:1 to a <see cref="Models.User"/>. Only
/// <see cref="FirstName"/> and <see cref="LastName"/> are required at provisioning time; the
/// remaining fields can be populated or updated later.
/// </summary>
public class UserInfo
{
    public long Id { get; init; }

    public Guid UserId { get; init; }
    public User User { get; init; } = null!;

    public required string FirstName { get; set; }
    public required string LastName { get; set; }

    public string? GovernmentId { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender? Gender { get; set; }
    public string? PhoneNumber { get; set; }
}
