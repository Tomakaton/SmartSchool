using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class CourseOfferingConfiguration : IEntityTypeConfiguration<CourseOffering>
{
    public void Configure(EntityTypeBuilder<CourseOffering> builder)
    {
        builder.ToTable("CourseOfferings", table =>
        {
            table.HasCheckConstraint(
                "CK_CourseOfferings_GradeLevel",
                "\"GradeLevel\" >= 1 AND \"GradeLevel\" <= 13");

            table.HasCheckConstraint(
                "CK_CourseOfferings_Units",
                "\"Units\" >= 1");
        });

        builder.HasKey(offering => offering.Id);

        builder.Property(offering => offering.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(offering => offering.GradeLevel)
            .IsRequired();

        builder.Property(offering => offering.Units)
            .IsRequired();

        builder.HasIndex(offering => new { offering.CourseId, offering.TermId, offering.Name })
            .IsUnique()
            .HasDatabaseName("IX_CourseOfferings_CourseId_TermId_Name");

        builder.HasIndex(offering => new { offering.InstitutionId, offering.TermId })
            .HasDatabaseName("IX_CourseOfferings_InstitutionId_TermId");

        builder.HasOne(offering => offering.Institution)
            .WithMany()
            .HasForeignKey(offering => offering.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(offering => offering.Course)
            .WithMany()
            .HasForeignKey(offering => offering.CourseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(offering => offering.Term)
            .WithMany()
            .HasForeignKey(offering => offering.TermId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
