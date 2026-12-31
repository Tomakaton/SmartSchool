using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Student;

public sealed record ParentChildSummaryResponse(
    Guid StudentId,
    string FirstName,
    string LastName,
    string? Homeroom,
    Guid InstitutionId,
    ParentRelationshipType RelationshipType);
