namespace SmartSchool.API.Models.Enums;

/// <summary>
/// Relationship type between a parent/guardian account and a student account
/// (<c>FATHER</c>, <c>MOTHER</c>, <c>GUARDIAN</c>, <c>OTHER</c>).
/// </summary>
public enum ParentRelationshipType
{
    Father,
    Mother,
    Guardian,
    Other
}
