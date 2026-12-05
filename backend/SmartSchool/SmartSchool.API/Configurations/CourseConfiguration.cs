using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses", table =>
        {
            table.HasCheckConstraint(
                "CK_Courses_GradeLevel",
                "\"GradeLevel\" >= 1 AND \"GradeLevel\" <= 13");

            table.HasCheckConstraint(
                "CK_Courses_DefaultUnits",
                "\"DefaultUnits\" >= 1");
        });

        builder.HasKey(course => course.Id);

        builder.Property(course => course.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(course => course.GradeLevel)
            .IsRequired();

        builder.Property(course => course.DefaultUnits)
            .IsRequired();

        builder.Property(course => course.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.HasIndex(course => new
            {
                course.InstitutionId,
                course.Name,
                course.GradeLevel
            })
            .IsUnique()
            .HasDatabaseName("IX_Courses_InstitutionId_Name_GradeLevel");

        builder.HasOne(course => course.Institution)
            .WithMany()
            .HasForeignKey(course => course.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
