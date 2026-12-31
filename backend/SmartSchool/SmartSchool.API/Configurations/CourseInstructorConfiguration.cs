using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Configurations.Converters;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class CourseInstructorConfiguration : IEntityTypeConfiguration<CourseInstructor>
{
    public void Configure(EntityTypeBuilder<CourseInstructor> builder)
    {
        builder.ToTable("CourseInstructors", table =>
        {
            table.HasCheckConstraint(
                "CK_CourseInstructors_ValidDates",
                "\"ValidFrom\" IS NULL OR \"ValidTo\" IS NULL OR \"ValidTo\" >= \"ValidFrom\"");

            table.HasCheckConstraint(
                "CK_CourseInstructors_InstructorRole",
                "\"InstructorRole\" IN ('PRIMARY', 'CO_TEACHER', 'TEACHER_ASSISTANT', 'SUBSTITUTE')");
        });

        builder.HasKey(instructor => instructor.Id);

        builder.Property(instructor => instructor.Id)
            .ValueGeneratedOnAdd();

        builder.Property(instructor => instructor.InstructorRole)
            .HasConversion(InstructorRoleValueConverter.Instance)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(instructor => instructor.ValidFrom);
        builder.Property(instructor => instructor.ValidTo);

        builder.HasIndex(instructor => new { instructor.CourseOfferingId, instructor.InstructorUserId })
            .HasDatabaseName("IX_CourseInstructors_CourseOfferingId_InstructorUserId");

        builder.HasOne(instructor => instructor.CourseOffering)
            .WithMany(offering => offering.Instructors)
            .HasForeignKey(instructor => instructor.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(instructor => instructor.InstructorUser)
            .WithMany()
            .HasForeignKey(instructor => instructor.InstructorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
