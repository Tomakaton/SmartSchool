using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.API.Configurations;

public class VerificationTokenConfiguration : IEntityTypeConfiguration<VerificationToken>
{
    public void Configure(EntityTypeBuilder<VerificationToken> builder)
    {
        builder.ToTable("VerificationTokens", table =>
        {
            table.HasCheckConstraint(
                "CK_VerificationTokens_TokenType",
                "\"TokenType\" IN ('MAGIC_LINK', 'PASSWORD_RESET')");

            table.HasCheckConstraint(
                "CK_VerificationTokens_ExpiresAfterCreated",
                "\"ExpiresAt\" > \"CreatedAt\"");
        });

        builder.HasKey(token => token.Id);

        builder.Property(token => token.Id)
            .ValueGeneratedOnAdd();

        builder.Property(token => token.TokenHash)
            .IsRequired()
            .HasMaxLength(128);

        builder.HasIndex(token => token.TokenHash)
            .IsUnique();

        // Explicit mapping so two-word enum names preserve the wire underscore (SCREAMING_SNAKE_CASE).
        builder.Property(token => token.TokenType)
            .HasConversion(
                type => ToWireName(type),
                value => FromWireName(value))
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(token => token.CreatedAt)
            .IsRequired();

        builder.Property(token => token.ExpiresAt)
            .IsRequired();

        builder.Property(token => token.Version)
            .IsRowVersion();

        // Used when revoking outstanding tokens of a given type for a user.
        builder.HasIndex(token => new
        {
            token.UserId,
            token.TokenType
        });

        builder.HasOne(token => token.User)
            .WithMany(user => user.VerificationTokens)
            .HasForeignKey(token => token.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static string ToWireName(VerificationTokenType type) => type switch
    {
        VerificationTokenType.MagicLink => "MAGIC_LINK",
        VerificationTokenType.PasswordReset => "PASSWORD_RESET",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    private static VerificationTokenType FromWireName(string value) => value switch
    {
        "MAGIC_LINK" => VerificationTokenType.MagicLink,
        "PASSWORD_RESET" => VerificationTokenType.PasswordReset,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
