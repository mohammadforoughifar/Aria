using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Entities.Commerce;

namespace Northwind.Data.Persistence.Configurations;

public class DiscountCampaignConfiguration : IEntityTypeConfiguration<DiscountCampaign>
{
    public void Configure(EntityTypeBuilder<DiscountCampaign> b)
    {
        b.ToTable("DiscountCampaigns", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Title).HasMaxLength(160).IsRequired();
        b.Property(x => x.Occasion).HasMaxLength(120);
        b.Property(x => x.Note).HasMaxLength(600);
        b.Property(x => x.MaxDiscountPerUnitToman).HasColumnType("decimal(18,2)");
        b.Property(x => x.StartsAt).HasColumnType("datetime2(3)");
        b.Property(x => x.EndsAt).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        b.HasMany(x => x.Targets)
            .WithOne(t => t.Campaign!)
            .HasForeignKey(t => t.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.IsActive, x.StartsAt, x.EndsAt })
            .HasDatabaseName("IX_DiscountCampaigns_Window");
    }
}

public class DiscountCampaignTargetConfiguration : IEntityTypeConfiguration<DiscountCampaignTarget>
{
    public void Configure(EntityTypeBuilder<DiscountCampaignTarget> b)
    {
        b.ToTable("DiscountCampaignTargets", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        // هدف یا محصول است یا دسته — هر دو خالی بی‌معناست.
        b.ToTable(t => t.HasCheckConstraint("CK_DiscountCampaignTargets_OneTarget",
            "[ProductId] IS NOT NULL OR [CategoryId] IS NOT NULL"));

        b.HasIndex(x => x.ProductId).HasDatabaseName("IX_DiscountCampaignTargets_Product");
        b.HasIndex(x => x.CategoryId).HasDatabaseName("IX_DiscountCampaignTargets_Category");
        b.HasIndex(x => new { x.CampaignId, x.ProductId, x.CategoryId })
            .IsUnique()
            .HasDatabaseName("UX_DiscountCampaignTargets_Target");
    }
}

public class BundleItemConfiguration : IEntityTypeConfiguration<BundleItem>
{
    public void Configure(EntityTypeBuilder<BundleItem> b)
    {
        b.ToTable("BundleItems", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        b.HasOne(x => x.BundleProduct)
            .WithMany(p => p.BundleItems)
            .HasForeignKey(x => x.BundleProductId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.ModuleProduct)
            .WithMany()
            .HasForeignKey(x => x.ModuleProductId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => new { x.BundleProductId, x.ModuleProductId })
            .IsUnique()
            .HasDatabaseName("UX_BundleItems_Bundle_Module");
    }
}
