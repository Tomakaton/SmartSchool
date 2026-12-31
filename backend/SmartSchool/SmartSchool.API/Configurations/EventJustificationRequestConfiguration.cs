using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class EventJustificationRequestConfiguration : IEntityTypeConfiguration<EventJustificationRequest>
{
    public void Configure(EntityTypeBuilder<EventJustificationRequest> builder)
    {
        builder.ToTable("EventJustificationRequests");

        builder.HasKey(request => request.Id);

        builder.Property(request => request.Id)
            .ValueGeneratedOnAdd();

        builder.Property(request => request.Message)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(request => request.SentAt)
            .IsRequired();

        builder.Property(request => request.WasHandled)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(request => request.HandledAt);

        builder.HasIndex(request => request.LessonEventId)
            .HasDatabaseName("IX_EventJustificationRequests_LessonEventId");

        builder.HasIndex(request => request.LessonEventId)
            .IsUnique()
            .HasFilter("\"WasHandled\" = FALSE")
            .HasDatabaseName("IX_EventJustificationRequests_LessonEventId_Pending");

        builder.HasIndex(request => request.UserId)
            .HasDatabaseName("IX_EventJustificationRequests_UserId");

        builder.HasOne(request => request.LessonEvent)
            .WithMany()
            .HasForeignKey(request => request.LessonEventId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(request => request.User)
            .WithMany()
            .HasForeignKey(request => request.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(request => request.HandledByUser)
            .WithMany()
            .HasForeignKey(request => request.HandledByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
