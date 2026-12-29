using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Commerce;

namespace Northwind.Data.Persistence.Configurations;

public sealed class UserPackageEntitlementConfiguration : IEntityTypeConfiguration<UserPackageEntitlement>
{
    public void Configure(EntityTypeBuilder<UserPackageEntitlement> b)
    {
        b.ToTable("UserPackageEntitlements", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.CategoryId, x.DeliveryType }).IsUnique();
        b.HasIndex(x => x.CategoryId);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
