using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Identity;

namespace Northwind.Data.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users", "dbo");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();   // شناسه سمتِ برنامه ساخته می‌شود

        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.VerifiedPhone).HasMaxLength(11);
        b.Property(x => x.Phone).HasMaxLength(32);
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.AvatarUrl).HasMaxLength(400);
        b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        b.Property(x => x.Company).HasMaxLength(200);
        b.Property(x => x.Country).HasMaxLength(80);
        b.Property(x => x.EconomicCode).HasMaxLength(32);
        b.Property(x => x.NationalId).HasMaxLength(32);

        b.Property(x => x.Role).HasConversion<int>();
        b.Property(x => x.AccountType).HasConversion<int>();

        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)");
        b.Property(x => x.LastLoginAt).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.Email).IsUnique().HasFilter("[Email] IS NOT NULL").HasDatabaseName("UX_Users_Email");
        b.HasIndex(x => x.VerifiedPhone).IsUnique().HasFilter("[VerifiedPhone] IS NOT NULL").HasDatabaseName("UX_Users_VerifiedPhone");
        b.HasIndex(x => new { x.Role, x.Locked }).HasDatabaseName("IX_Users_Role_Locked");
    }
}
