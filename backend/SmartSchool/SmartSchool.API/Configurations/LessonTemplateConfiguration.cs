using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class LessonTemplateConfiguration : IEntityTypeConfiguration<LessonTemplate>
{
    public void Configure(EntityTypeBuilder<LessonTemplate> builder)
    {
        builder.ToTable("LessonTemplates", table =>
        {
            table.HasCheckConstraint(
                "CK_LessonTemplates_DayOfWeek",
                "\"DayOfWeek\" >= 1 AND \"DayOfWeek\" <= 7");

            table.HasCheckConstraint(
                "CK_LessonTemplates_TimeRange",
                "\"EndTime\" > \"StartTime\"");
        });

        builder.HasKey(template => template.Id);

        builder.Property(template => template.Id)
            .ValueGeneratedOnAdd();

        builder.Property(template => template.DayOfWeek)
            .IsRequired();

        builder.Property(template => template.StartTime)
            .IsRequired();

        builder.Property(template => template.EndTime)
            .IsRequired();

        builder.Property(template => template.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.HasIndex(template => new { template.RoomId, template.DayOfWeek })
            .HasFilter("\"IsActive\" = TRUE")
            .HasDatabaseName("IX_LessonTemplates_RoomId_DayOfWeek_Active");

        builder.HasIndex(template => template.CourseOfferingId)
            .HasDatabaseName("IX_LessonTemplates_CourseOfferingId");

        builder.HasOne(template => template.CourseOffering)
            .WithMany()
            .HasForeignKey(template => template.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(template => template.Room)
            .WithMany()
            .HasForeignKey(template => template.RoomId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
