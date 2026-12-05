using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class BuildingConfiguration : IEntityTypeConfiguration<Building>
{
    public void Configure(EntityTypeBuilder<Building> builder)
    {
        builder.ToTable("Buildings");

        builder.HasKey(building => building.Id);

        builder.Property(building => building.Id)
            .ValueGeneratedOnAdd();

        builder.Property(building => building.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(building => new
            {
                building.InstitutionId,
                building.Name
            })
            .IsUnique()
            .HasDatabaseName("IX_Buildings_InstitutionId_Name");

        builder.HasOne(building => building.Institution)
            .WithMany()
            .HasForeignKey(building => building.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
