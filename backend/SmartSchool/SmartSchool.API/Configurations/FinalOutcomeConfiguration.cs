using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class FinalOutcomeConfiguration : IEntityTypeConfiguration<FinalOutcome>
{
    public void Configure(EntityTypeBuilder<FinalOutcome> builder)
    {
        builder.ToTable("FinalOutcomes", table =>
        {
            table.HasCheckConstraint(
                "CK_FinalOutcomes_FinalScore",
                "\"FinalScore\" >= 0 AND \"FinalScore\" <= 100");

            table.HasCheckConstraint(
                "CK_FinalOutcomes_Version",
                "\"Version\" >= 1");
        });

        builder.HasKey(outcome => outcome.Id);

        builder.Property(outcome => outcome.Id)
            .ValueGeneratedOnAdd();

        builder.Property(outcome => outcome.FinalScore)
            .IsRequired();

        builder.Property(outcome => outcome.Version)
            .IsRequired();

        builder.Property(outcome => outcome.CalculatedAt)
            .IsRequired();

        builder.Property(outcome => outcome.IsFinal)
            .IsRequired()
            .HasDefaultValue(false);

        builder.HasIndex(outcome => new { outcome.CourseOfferingId, outcome.StudentUserId, outcome.Version })
            .IsUnique()
            .HasDatabaseName("IX_FinalOutcomes_CourseOfferingId_StudentUserId_Version");

        builder.HasIndex(outcome => new { outcome.StudentUserId, outcome.CourseOfferingId })
            .HasDatabaseName("IX_FinalOutcomes_StudentUserId_CourseOfferingId");

        builder.HasOne(outcome => outcome.CourseOffering)
            .WithMany()
            .HasForeignKey(outcome => outcome.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(outcome => outcome.StudentUser)
            .WithMany()
            .HasForeignKey(outcome => outcome.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
