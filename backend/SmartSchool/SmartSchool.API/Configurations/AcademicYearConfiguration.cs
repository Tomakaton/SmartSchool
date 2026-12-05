using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class AcademicYearConfiguration : IEntityTypeConfiguration<AcademicYear>
{
    public void Configure(EntityTypeBuilder<AcademicYear> builder)
    {
        builder.ToTable("AcademicYears", table =>
        {
            table.HasCheckConstraint(
                "CK_AcademicYears_ValidDates",
                "\"EndDate\" > \"StartDate\"");
        });

        builder.HasKey(academicYear => academicYear.Id);

        builder.Property(academicYear => academicYear.Id)
            .ValueGeneratedOnAdd();

        builder.Property(academicYear => academicYear.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(academicYear => academicYear.StartDate)
            .IsRequired();

        builder.Property(academicYear => academicYear.EndDate)
            .IsRequired();

        builder.Property(academicYear => academicYear.IsCurrent)
            .IsRequired()
            .HasDefaultValue(false);

        builder.HasIndex(academicYear => new
            {
                academicYear.InstitutionId,
                academicYear.Name
            })
            .IsUnique()
            .HasDatabaseName("IX_AcademicYears_InstitutionId_Name");

        builder.HasIndex(academicYear => academicYear.InstitutionId)
            .IsUnique()
            .HasFilter("\"IsCurrent\" = TRUE")
            .HasDatabaseName("IX_AcademicYears_InstitutionId_IsCurrent");

        builder.HasOne(academicYear => academicYear.Institution)
            .WithMany()
            .HasForeignKey(academicYear => academicYear.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
