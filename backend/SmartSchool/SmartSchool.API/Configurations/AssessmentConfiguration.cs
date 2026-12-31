using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Configurations.Converters;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class AssessmentConfiguration : IEntityTypeConfiguration<Assessment>
{
    public void Configure(EntityTypeBuilder<Assessment> builder)
    {
        builder.ToTable("Assessments", table =>
        {
            table.HasCheckConstraint(
                "CK_Assessments_Weight",
                "\"Weight\" >= 1 AND \"Weight\" <= 100");

            table.HasCheckConstraint(
                "CK_Assessments_MaxScore",
                "\"MaxScore\" >= 1");

            table.HasCheckConstraint(
                "CK_Assessments_Type",
                "\"Type\" IN ('TEST', 'QUIZ', 'PROJECT', 'HOMEWORK', 'EXAM', 'LAB', 'PARTICIPATION', 'OTHER')");
        });

        builder.HasKey(assessment => assessment.Id);

        builder.Property(assessment => assessment.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(assessment => assessment.Type)
            .HasConversion(AssessmentTypeValueConverter.Instance)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(assessment => assessment.Weight)
            .IsRequired();

        builder.Property(assessment => assessment.MaxScore)
            .IsRequired();

        builder.Property(assessment => assessment.IsExternal)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(assessment => assessment.IsPublished)
            .IsRequired()
            .HasDefaultValue(false);

        builder.HasIndex(assessment => assessment.CourseOfferingId)
            .HasDatabaseName("IX_Assessments_CourseOfferingId");

        builder.HasOne(assessment => assessment.CourseOffering)
            .WithMany()
            .HasForeignKey(assessment => assessment.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(assessment => assessment.PublishedByUser)
            .WithMany()
            .HasForeignKey(assessment => assessment.PublishedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
