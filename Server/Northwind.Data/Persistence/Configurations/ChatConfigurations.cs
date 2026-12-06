using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Data.Entities.Support;

namespace Northwind.Data.Persistence.Configurations;

public class ChatConversationConfiguration : IEntityTypeConfiguration<ChatConversation>
{
    public void Configure(EntityTypeBuilder<ChatConversation> b)
    {
        b.ToTable("ChatConversations", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.SessionKey).HasMaxLength(64).IsRequired();
        b.Property(x => x.GuestName).HasMaxLength(160);
        b.Property(x => x.PageUrl).HasMaxLength(400);

        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)");
        b.Property(x => x.LastActivityAt).HasColumnType("datetime2(3)");

        /* اگر کاربر حذف شود گفت‌وگوهایش هم می‌روند — داده‌ای یتیم نمی‌مانَد. */
        b.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => x.SessionKey).HasDatabaseName("IX_ChatConversations_Session");
        b.HasIndex(x => x.LastActivityAt).HasDatabaseName("IX_ChatConversations_Activity");
    }
}

public class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> b)
    {
        b.ToTable("ChatMessages", "dbo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Role).HasMaxLength(16).IsRequired();
        b.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Source).HasMaxLength(24);
        b.Property(x => x.LinkUrl).HasMaxLength(400);

        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        b.HasOne(x => x.Conversation)
            .WithMany(c => c.Messages)
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.ConversationId, x.CreatedAt })
            .HasDatabaseName("IX_ChatMessages_Conversation_Date");
    }
}
