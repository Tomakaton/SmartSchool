using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("Lessons");

        builder.HasKey(lesson => lesson.Id);

        builder.Property(lesson => lesson.Date)
            .IsRequired();

        builder.HasIndex(lesson => new { lesson.LessonTemplateId, lesson.Date })
            .IsUnique()
            .HasDatabaseName("IX_Lessons_LessonTemplateId_Date");

        builder.HasOne(lesson => lesson.LessonTemplate)
            .WithMany()
            .HasForeignKey(lesson => lesson.LessonTemplateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
