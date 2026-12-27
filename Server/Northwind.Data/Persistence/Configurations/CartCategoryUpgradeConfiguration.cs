using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Identity;

namespace Northwind.Data.Persistence.Configurations;

public sealed class CartCategoryUpgradeConfiguration : IEntityTypeConfiguration<CartCategoryUpgrade>
{
    public void Configure(EntityTypeBuilder<CartCategoryUpgrade> b)
    {
        b.ToTable("CartCategoryUpgrades", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.CategoryId }).IsUnique();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
