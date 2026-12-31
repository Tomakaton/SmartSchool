using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class HomeroomAssignmentConfiguration : IEntityTypeConfiguration<HomeroomAssignment>
{
    public void Configure(EntityTypeBuilder<HomeroomAssignment> builder)
    {
        builder.ToTable("HomeroomAssignments", table =>
        {
            table.HasCheckConstraint(
                "CK_HomeroomAssignments_ValidDates",
                "\"AssignedTo\" IS NULL OR \"AssignedTo\" >= \"AssignedFrom\"");
        });

        builder.HasKey(assignment => assignment.Id);

        builder.Property(assignment => assignment.Id)
            .ValueGeneratedOnAdd();

        builder.Property(assignment => assignment.AssignedFrom)
            .IsRequired();

        builder.Property(assignment => assignment.AssignedTo);

        builder.HasIndex(assignment => new { assignment.HomeroomId, assignment.StudentUserId })
            .IsUnique()
            .HasFilter("\"AssignedTo\" IS NULL")
            .HasDatabaseName("IX_HomeroomAssignments_HomeroomId_StudentUserId_Active");

        builder.HasIndex(assignment => new { assignment.StudentUserId, assignment.AssignedTo })
            .HasDatabaseName("IX_HomeroomAssignments_StudentUserId_AssignedTo");

        builder.HasOne(assignment => assignment.Homeroom)
            .WithMany(homeroom => homeroom.Assignments)
            .HasForeignKey(assignment => assignment.HomeroomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(assignment => assignment.StudentUser)
            .WithMany()
            .HasForeignKey(assignment => assignment.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
