using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Contracts.Offerings;

public sealed record OfferingStudentResponse(
    Guid StudentId,
    string FirstName,
    string LastName,
    DateOnly EnrolledFrom,
    DateOnly? EnrolledTo,
    EnrollmentStatus Status);
