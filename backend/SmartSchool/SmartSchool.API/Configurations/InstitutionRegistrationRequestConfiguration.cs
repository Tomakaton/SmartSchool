using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Configurations.Converters;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations;

public class InstitutionRegistrationRequestConfiguration
    : IEntityTypeConfiguration<InstitutionRegistrationRequest>
{
    public void Configure(EntityTypeBuilder<InstitutionRegistrationRequest> builder)
    {
        builder.ToTable("InstitutionRegistrationRequests", table =>
        {
            table.HasCheckConstraint(
                "CK_InstitutionRegistrationRequests_Status",
                "\"Status\" IN ('PENDING', 'APPROVED', 'REJECTED')");

            table.HasCheckConstraint(
                "CK_InstitutionRegistrationRequests_Gender",
                "\"Gender\" IN ('MALE', 'FEMALE', 'OTHER')");
        });

        builder.HasKey(request => request.Id);

        builder.Property(request => request.InstitutionName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(request => request.InstitutionType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(request => request.Address)
            .HasMaxLength(500);

        builder.Property(request => request.TimeZoneId)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(request => request.ContactEmail)
            .IsRequired()
            .HasColumnType("citext")
            .HasMaxLength(256);

        builder.Property(request => request.ContactFirstName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(request => request.ContactLastName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(request => request.GovernmentId)
            .HasMaxLength(50);

        builder.Property(request => request.DateOfBirth);

        builder.Property(request => request.Gender)
            .HasConversion(GenderValueConverter.Instance)
            .HasMaxLength(20);

        builder.Property(request => request.PhoneNumber)
            .HasMaxLength(32);

        builder.Property(request => request.Status)
            .HasConversion(
                status => ToWireName(status),
                value => FromWireName(value))
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(request => request.SubmittedAt)
            .IsRequired();

        builder.Property(request => request.RejectionReason)
            .HasMaxLength(500);

        builder.Property(request => request.Version)
            .IsRowVersion();

        builder.HasIndex(request => new
        {
            request.Status,
            request.SubmittedAt
        });

        builder.HasOne(request => request.ReviewedByUser)
            .WithMany()
            .HasForeignKey(request => request.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static string ToWireName(InstitutionRegistrationRequestStatus status) => status switch
    {
        InstitutionRegistrationRequestStatus.Pending => "PENDING",
        InstitutionRegistrationRequestStatus.Approved => "APPROVED",
        InstitutionRegistrationRequestStatus.Rejected => "REJECTED",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    private static InstitutionRegistrationRequestStatus FromWireName(string value) => value switch
    {
        "PENDING" => InstitutionRegistrationRequestStatus.Pending,
        "APPROVED" => InstitutionRegistrationRequestStatus.Approved,
        "REJECTED" => InstitutionRegistrationRequestStatus.Rejected,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
