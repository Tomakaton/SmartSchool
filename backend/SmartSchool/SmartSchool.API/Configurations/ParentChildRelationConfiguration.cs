using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSchool.API.Configurations.Converters;
using SmartSchool.API.Models;

namespace SmartSchool.API.Configurations;

public class ParentChildRelationConfiguration : IEntityTypeConfiguration<ParentChildRelation>
{
    public void Configure(EntityTypeBuilder<ParentChildRelation> builder)
    {
        builder.ToTable("ParentChildRelations", table =>
        {
            table.HasCheckConstraint(
                "CK_ParentChildRelations_ValidDates",
                "\"ValidTo\" IS NULL OR \"ValidTo\" >= \"ValidFrom\"");

            table.HasCheckConstraint(
                "CK_ParentChildRelations_NoSelfLink",
                "\"ParentUserId\" <> \"ChildUserId\"");

            table.HasCheckConstraint(
                "CK_ParentChildRelations_RelationType",
                "\"RelationType\" IN ('FATHER', 'MOTHER', 'GUARDIAN', 'OTHER')");
        });

        builder.HasKey(relation => relation.Id);

        builder.Property(relation => relation.Id)
            .ValueGeneratedOnAdd();

        builder.Property(relation => relation.RelationType)
            .HasConversion(ParentRelationshipTypeValueConverter.Instance)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(relation => relation.ValidFrom)
            .IsRequired();

        builder.Property(relation => relation.ValidTo);

        builder.HasIndex(relation => new { relation.ParentUserId, relation.ChildUserId })
            .IsUnique()
            .HasFilter("\"ValidTo\" IS NULL")
            .HasDatabaseName("IX_ParentChildRelations_ParentUserId_ChildUserId_Active");

        builder.HasIndex(relation => relation.ChildUserId)
            .HasDatabaseName("IX_ParentChildRelations_ChildUserId");

        builder.HasOne(relation => relation.ParentUser)
            .WithMany()
            .HasForeignKey(relation => relation.ParentUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(relation => relation.ChildUser)
            .WithMany()
            .HasForeignKey(relation => relation.ChildUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
