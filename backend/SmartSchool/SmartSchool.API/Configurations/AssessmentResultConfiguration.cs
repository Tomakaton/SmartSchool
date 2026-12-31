using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class AssessmentResultConfiguration : IEntityTypeConfiguration<AssessmentResult>
{
    public void Configure(EntityTypeBuilder<AssessmentResult> builder)
    {
        builder.ToTable("AssessmentResults", table =>
        {
            table.HasCheckConstraint(
                "CK_AssessmentResults_RawScore",
                "\"RawScore\" >= 0");
        });

        builder.HasKey(result => result.Id);

        builder.Property(result => result.RawScore)
            .IsRequired();

        builder.Property(result => result.RecordedAt)
            .IsRequired();

        builder.HasIndex(result => new { result.AssessmentId, result.StudentUserId })
            .IsUnique()
            .HasDatabaseName("IX_AssessmentResults_AssessmentId_StudentUserId");

        builder.HasIndex(result => result.StudentUserId)
            .HasDatabaseName("IX_AssessmentResults_StudentUserId");

        builder.HasOne(result => result.Assessment)
            .WithMany(assessment => assessment.Results)
            .HasForeignKey(result => result.AssessmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(result => result.StudentUser)
            .WithMany()
            .HasForeignKey(result => result.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(result => result.RecordedByUser)
            .WithMany()
            .HasForeignKey(result => result.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
