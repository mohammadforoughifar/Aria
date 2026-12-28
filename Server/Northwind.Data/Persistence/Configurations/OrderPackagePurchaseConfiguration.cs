using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Commerce;

namespace Northwind.Data.Persistence.Configurations;

public sealed class OrderPackagePurchaseConfiguration : IEntityTypeConfiguration<OrderPackagePurchase>
{
    public void Configure(EntityTypeBuilder<OrderPackagePurchase> b)
    {
        b.ToTable("OrderPackagePurchases", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ProductIdsJson).IsRequired();
        b.HasIndex(x => new { x.OrderId, x.CategoryId }).IsUnique();
        b.HasIndex(x => x.CategoryId);
        b.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
