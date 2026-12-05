using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("Rooms", table =>
        {
            table.HasCheckConstraint(
                "CK_Rooms_Capacity",
                "\"Capacity\" > 0");
        });

        builder.HasKey(room => room.Id);

        builder.Property(room => room.Id)
            .ValueGeneratedOnAdd();

        builder.Property(room => room.RoomNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(room => room.Capacity)
            .IsRequired();

        builder.HasIndex(room => new
            {
                room.BuildingId,
                room.RoomNumber
            })
            .IsUnique()
            .HasDatabaseName("IX_Rooms_BuildingId_RoomNumber");

        builder.HasOne(room => room.Building)
            .WithMany(building => building.Rooms)
            .HasForeignKey(room => room.BuildingId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
