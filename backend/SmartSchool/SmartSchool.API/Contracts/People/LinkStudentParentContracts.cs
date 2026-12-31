using System.Text.Json.Serialization;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.People;

public sealed record LinkStudentParentRequest(
    [property: JsonRequired] Guid ParentId,
    [property: JsonRequired] ParentRelationshipType RelationshipType);

public sealed record StudentParentLinkResponse(
    Guid StudentId,
    Guid ParentId,
    ParentRelationshipType RelationshipType);
