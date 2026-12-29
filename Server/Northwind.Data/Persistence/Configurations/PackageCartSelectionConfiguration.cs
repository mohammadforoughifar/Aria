using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Identity;
using Northwind.Data.Entities.Commerce;

namespace Northwind.Data.Persistence.Configurations;

public sealed class PackageCartSelectionConfiguration : IEntityTypeConfiguration<PackageCartSelection>
{
    public void Configure(EntityTypeBuilder<PackageCartSelection> b)
    {
        b.ToTable("PackageCartSelections", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.SessionKey).HasMaxLength(64).IsRequired();
        b.Property(x => x.ProductIdsJson).IsRequired();
        b.HasIndex(x => new { x.SessionKey, x.CategoryId, x.DeliveryType }).IsUnique();
        b.HasIndex(x => x.UserId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.OrderId);
    }
}
