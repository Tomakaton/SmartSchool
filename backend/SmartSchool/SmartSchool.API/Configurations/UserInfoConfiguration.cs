using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Configurations.Converters;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations;

public class UserInfoConfiguration : IEntityTypeConfiguration<UserInfo>
{
    public void Configure(EntityTypeBuilder<UserInfo> builder)
    {
        builder.ToTable("UserInfos", table =>
        {
            table.HasCheckConstraint(
                "CK_UserInfos_Gender",
                "\"Gender\" IN ('MALE', 'FEMALE', 'OTHER')");
        });

        builder.HasKey(info => info.Id);

        builder.Property(info => info.Id)
            .ValueGeneratedOnAdd();

        builder.Property(info => info.FirstName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(info => info.LastName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(info => info.GovernmentId)
            .HasMaxLength(50);

        builder.Property(info => info.DateOfBirth);

        builder.Property(info => info.Gender)
            .HasConversion(GenderValueConverter.Instance)
            .HasMaxLength(20);

        builder.Property(info => info.PhoneNumber)
            .HasMaxLength(32);

        builder.HasOne(info => info.User)
            .WithOne(user => user.UserInfo)
            .HasForeignKey<UserInfo>(info => info.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
