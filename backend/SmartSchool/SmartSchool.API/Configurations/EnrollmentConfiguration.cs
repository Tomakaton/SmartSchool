using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Configurations.Converters;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("Enrollments", table =>
        {
            table.HasCheckConstraint(
                "CK_Enrollments_ValidDates",
                "\"EnrolledTo\" IS NULL OR \"EnrolledTo\" >= \"EnrolledFrom\"");

            table.HasCheckConstraint(
                "CK_Enrollments_Status",
                "\"Status\" IN ('ACTIVE', 'ENDED')");
        });

        builder.HasKey(enrollment => enrollment.Id);

        builder.Property(enrollment => enrollment.Status)
            .HasConversion(EnrollmentStatusValueConverter.Instance)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(enrollment => enrollment.EnrolledFrom)
            .IsRequired();

        builder.Property(enrollment => enrollment.EnrolledTo);

        builder.HasIndex(enrollment => new { enrollment.CourseOfferingId, enrollment.StudentUserId })
            .IsUnique()
            .HasFilter("\"EnrolledTo\" IS NULL")
            .HasDatabaseName("IX_Enrollments_CourseOfferingId_StudentUserId_Active");

        builder.HasIndex(enrollment => new { enrollment.StudentUserId, enrollment.EnrolledTo })
            .HasDatabaseName("IX_Enrollments_StudentUserId_EnrolledTo");

        builder.HasOne(enrollment => enrollment.CourseOffering)
            .WithMany(offering => offering.Enrollments)
            .HasForeignKey(enrollment => enrollment.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(enrollment => enrollment.StudentUser)
            .WithMany()
            .HasForeignKey(enrollment => enrollment.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
