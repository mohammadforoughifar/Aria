using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Commerce;

namespace Northwind.Data.Persistence.Configurations;

public sealed class CategoryCapacityConfiguration : IEntityTypeConfiguration<CategoryCapacity>
{
    public void Configure(EntityTypeBuilder<CategoryCapacity> b)
    {
        b.ToTable("CategoryCapacities", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.UserId, x.CategoryId }).IsUnique();
        b.HasOne<Northwind.Data.Entities.Identity.User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Northwind.Data.Entities.Catalog.Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OrderCategoryCapacityConfiguration : IEntityTypeConfiguration<OrderCategoryCapacity>
{
    public void Configure(EntityTypeBuilder<OrderCategoryCapacity> b)
    {
        b.ToTable("OrderCategoryCapacities", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.CategoryName).HasMaxLength(160).IsRequired();
        b.HasIndex(x => new { x.OrderId, x.CategoryId }).IsUnique();
        b.HasOne(x => x.Order).WithMany(x => x.CategoryCapacities).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}
