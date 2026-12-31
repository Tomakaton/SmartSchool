using System.ComponentModel.DataAnnotations;

namespace SmartSchool.API.Contracts.Student;

public sealed record SubmitJustificationRequest(
    [param: Required, MaxLength(1000)] string Message);

public sealed record SubmitJustificationResponse(
    long Id,
    string Message,
    DateTime SentAt,
    bool WasHandled);
