using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Configurations.Converters;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class LessonEventConfiguration : IEntityTypeConfiguration<LessonEvent>
{
    public void Configure(EntityTypeBuilder<LessonEvent> builder)
    {
        builder.ToTable("LessonEvents", table =>
        {
            table.HasCheckConstraint(
                "CK_LessonEvents_Type",
                "\"Type\" IN ('ABSENT', 'LATE')");
        });

        builder.HasKey(lessonEvent => lessonEvent.Id);

        builder.Property(lessonEvent => lessonEvent.Id)
            .ValueGeneratedOnAdd();

        builder.Property(lessonEvent => lessonEvent.Type)
            .HasConversion(LessonEventTypeValueConverter.Instance)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(lessonEvent => lessonEvent.IsJustified)
            .IsRequired()
            .HasDefaultValue(false);

        builder.HasIndex(lessonEvent => new { lessonEvent.LessonId, lessonEvent.UserId })
            .IsUnique()
            .HasDatabaseName("IX_LessonEvents_LessonId_UserId");

        builder.HasIndex(lessonEvent => lessonEvent.UserId)
            .HasDatabaseName("IX_LessonEvents_UserId");

        builder.HasOne(lessonEvent => lessonEvent.Lesson)
            .WithMany(lesson => lesson.Events)
            .HasForeignKey(lessonEvent => lessonEvent.LessonId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(lessonEvent => lessonEvent.User)
            .WithMany()
            .HasForeignKey(lessonEvent => lessonEvent.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
