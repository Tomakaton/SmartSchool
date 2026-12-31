using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Models;

/// <summary>
/// Temporal relationship linking a parent/guardian user to a student user.
/// </summary>
public class ParentChildRelation
{
    public long Id { get; init; }

    public Guid ParentUserId { get; init; }
    public User ParentUser { get; init; } = null!;

    public Guid ChildUserId { get; init; }
    public User ChildUser { get; init; } = null!;

    public ParentRelationshipType RelationType { get; set; }

    public DateOnly ValidFrom { get; init; }
    public DateOnly? ValidTo { get; set; }
}
