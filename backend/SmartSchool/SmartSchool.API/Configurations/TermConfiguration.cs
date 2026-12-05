using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class TermConfiguration : IEntityTypeConfiguration<Term>
{
    public void Configure(EntityTypeBuilder<Term> builder)
    {
        builder.ToTable("Terms", table =>
        {
            table.HasCheckConstraint(
                "CK_Terms_ValidDates",
                "\"EndDate\" > \"StartDate\"");
        });

        builder.HasKey(term => term.Id);

        builder.Property(term => term.Id)
            .ValueGeneratedOnAdd();

        builder.Property(term => term.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(term => term.StartDate)
            .IsRequired();

        builder.Property(term => term.EndDate)
            .IsRequired();

        builder.Property(term => term.IsActive)
            .IsRequired()
            .HasDefaultValue(false);

        builder.HasIndex(term => new
            {
                term.AcademicYearId,
                term.Name
            })
            .IsUnique()
            .HasDatabaseName("IX_Terms_AcademicYearId_Name");

        builder.HasIndex(term => term.AcademicYearId)
            .IsUnique()
            .HasFilter("\"IsActive\" = TRUE")
            .HasDatabaseName("IX_Terms_AcademicYearId_IsActive");

        builder.HasOne(term => term.AcademicYear)
            .WithMany(academicYear => academicYear.Terms)
            .HasForeignKey(term => term.AcademicYearId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
