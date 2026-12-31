using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class HomeroomConfiguration : IEntityTypeConfiguration<Homeroom>
{
    public void Configure(EntityTypeBuilder<Homeroom> builder)
    {
        builder.ToTable("Homerooms", table =>
        {
            table.HasCheckConstraint(
                "CK_Homerooms_GradeLevel",
                "\"GradeLevel\" >= 1 AND \"GradeLevel\" <= 13");
        });

        builder.HasKey(homeroom => homeroom.Id);

        builder.Property(homeroom => homeroom.Id)
            .ValueGeneratedOnAdd();

        builder.Property(homeroom => homeroom.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(homeroom => homeroom.GradeLevel)
            .IsRequired();

        builder.HasIndex(homeroom => new { homeroom.AcademicYearId, homeroom.Name })
            .IsUnique()
            .HasDatabaseName("IX_Homerooms_AcademicYearId_Name");

        builder.HasOne(homeroom => homeroom.AcademicYear)
            .WithMany()
            .HasForeignKey(homeroom => homeroom.AcademicYearId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(homeroom => homeroom.Room)
            .WithMany()
            .HasForeignKey(homeroom => homeroom.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(homeroom => homeroom.EducatorUser)
            .WithMany()
            .HasForeignKey(homeroom => homeroom.EducatorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
