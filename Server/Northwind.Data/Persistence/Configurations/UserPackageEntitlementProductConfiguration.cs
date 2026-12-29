using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Commerce;

namespace Northwind.Data.Persistence.Configurations;

public sealed class UserPackageEntitlementProductConfiguration : IEntityTypeConfiguration<UserPackageEntitlementProduct>
{
    public void Configure(EntityTypeBuilder<UserPackageEntitlementProduct> b)
    {
        b.ToTable("UserPackageEntitlementProducts", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.EntitlementId, x.ProductId }).IsUnique();
        b.HasIndex(x => x.ProductId);
        b.HasOne(x => x.Entitlement).WithMany(x => x.Products).HasForeignKey(x => x.EntitlementId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
