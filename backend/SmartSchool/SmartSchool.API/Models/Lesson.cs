namespace SmartSchool.API.Models;

/// <summary>
/// A concrete lesson occurrence materialized lazily from a <see cref="Models.LessonTemplate"/>
/// on a specific calendar date.
/// </summary>
public class Lesson
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public long LessonTemplateId { get; init; }
    public LessonTemplate LessonTemplate { get; init; } = null!;

    public DateOnly Date { get; init; }

    public ICollection<LessonEvent> Events { get; init; } = [];
}
