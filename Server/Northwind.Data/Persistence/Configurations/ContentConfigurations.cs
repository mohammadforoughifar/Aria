using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Content;

namespace Northwind.Data.Persistence.Configurations;

public class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> b)
    {
        b.ToTable("Articles", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Slug).HasMaxLength(160).IsRequired();
        b.Property(x => x.Title).HasMaxLength(240).IsRequired();
        b.Property(x => x.Excerpt).HasMaxLength(600).IsRequired();
        b.Property(x => x.Body).IsRequired();
        b.Property(x => x.Category).HasMaxLength(80);
        b.Property(x => x.PublishedAt).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("UX_Articles_Slug");
        b.HasIndex(x => new { x.IsPublished, x.PublishedAt }).HasDatabaseName("IX_Articles_Published_Date");
    }
}

public class TestimonialConfiguration : IEntityTypeConfiguration<Testimonial>
{
    public void Configure(EntityTypeBuilder<Testimonial> b)
    {
        b.ToTable("Testimonials", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.AuthorName).HasMaxLength(160).IsRequired();
        b.Property(x => x.AuthorRole).HasMaxLength(160).IsRequired();
        b.Property(x => x.Company).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quote).HasMaxLength(1000).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        // تجربهٔ مشتری: متن، صدا یا ویدیو (دورِ ۳۱)
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.MediaUrl).HasMaxLength(400);
        b.Property(x => x.PosterUrl).HasMaxLength(400);

        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();

        b.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        // تجربه‌هایِ یک محصول (صفحهٔ جزییاتِ محصول) — با حذفِ محصول، تهی می‌شود.
        b.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasIndex(x => new { x.ProductId, x.IsPublished }).HasDatabaseName("IX_Testimonials_Product_Published");

        b.HasIndex(x => new { x.IsPublished, x.SortOrder }).HasDatabaseName("IX_Testimonials_Published_Order");
        b.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("IX_Testimonials_Status_Date");
    }
}

public class FaqConfiguration : IEntityTypeConfiguration<Faq>
{
    public void Configure(EntityTypeBuilder<Faq> b)
    {
        b.ToTable("Faqs", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Question).HasMaxLength(400).IsRequired();
        b.Property(x => x.Answer).HasMaxLength(4000).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.SortOrder).HasDatabaseName("IX_Faqs_SortOrder");
    }
}

public class SiteSettingsConfiguration : IEntityTypeConfiguration<SiteSettings>
{
    public void Configure(EntityTypeBuilder<SiteSettings> b)
    {
        b.ToTable("SiteSettings", "dbo");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();    // رکوردِ تکی، شناسه همیشه ۱

        b.Property(x => x.SiteName).HasMaxLength(160).IsRequired();
        b.Property(x => x.LogoUrl).HasMaxLength(400);
        b.Property(x => x.OfficeAddress).HasMaxLength(600).IsRequired();
        b.Property(x => x.OfficeMapUrl).HasMaxLength(400);
        b.Property(x => x.SupportHours).HasMaxLength(600);
        b.Property(x => x.SupportEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.SalesEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.SupportPhone).HasMaxLength(32).IsRequired();
        b.Property(x => x.HeroHeadline).HasMaxLength(240).IsRequired();
        b.Property(x => x.HeroSubheading).HasMaxLength(600).IsRequired();
        b.Property(x => x.AboutJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.AgenciesJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.SocialLinksJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.SiteRules).HasColumnType("nvarchar(max)");
        b.Property(x => x.Announcement).HasMaxLength(400);

        /* ---- پیامک (دورِ ۴۱) ---- */
        b.Property(x => x.SmsProvider).HasMaxLength(32).IsRequired();
        b.Property(x => x.SmsApiKey).HasMaxLength(120);
        b.Property(x => x.SmsSenderNumber).HasMaxLength(20);
        b.Property(x => x.SmsAdminNumber).HasMaxLength(20);

        /* ---- چت‌بات (دورِ ۷۲) ---- */
        b.Property(x => x.ChatbotApiKey).HasMaxLength(200);
        b.Property(x => x.ChatbotBaseUrl).HasMaxLength(300);
        b.Property(x => x.ChatbotModel).HasMaxLength(80).IsRequired();
        b.Property(x => x.ChatbotWelcome).HasMaxLength(600);

        b.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)");
    }
}

public class DemoRequestConfiguration : IEntityTypeConfiguration<DemoRequest>
{
    public void Configure(EntityTypeBuilder<DemoRequest> b)
    {
        b.ToTable("DemoRequests", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.Company).HasMaxLength(200);
        b.Property(x => x.CompanySize).HasMaxLength(40);
        b.Property(x => x.Topic).HasMaxLength(120);
        b.Property(x => x.Phone).HasMaxLength(32);
        b.Property(x => x.Message).HasMaxLength(2000);
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        b.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("IX_DemoRequests_User_Date");
        b.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("IX_DemoRequests_Status_Date");
    }
}

public class ContactMessageConfiguration : IEntityTypeConfiguration<ContactMessage>
{
    public void Configure(EntityTypeBuilder<ContactMessage> b)
    {
        b.ToTable("ContactMessages", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.Company).HasMaxLength(200);
        b.Property(x => x.Topic).HasMaxLength(80).IsRequired();
        b.Property(x => x.Message).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.IsRead, x.CreatedAt }).HasDatabaseName("IX_ContactMessages_Read_Date");
    }
}
