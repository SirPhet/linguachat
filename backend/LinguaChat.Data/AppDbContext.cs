using LinguaChat.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinguaChat.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationMember> ConversationMembers => Set<ConversationMember>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageTranslation> MessageTranslations => Set<MessageTranslation>();
    public DbSet<SavedPhrase> SavedPhrases => Set<SavedPhrase>();
    public DbSet<UploadedImage> UploadedImages => Set<UploadedImage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<UploadedImage>(e =>
        {
            e.HasKey(x => x.Name);
            e.Property(x => x.Name).HasMaxLength(64);
            e.Property(x => x.ContentType).HasMaxLength(32);
            e.HasOne(x => x.Uploader).WithMany().HasForeignKey(x => x.UploaderId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
            e.Property(x => x.Username).HasMaxLength(32);
            e.Property(x => x.DisplayName).HasMaxLength(64);
            e.Property(x => x.PreferredLanguage).HasMaxLength(8);
        });

        b.Entity<Friendship>(e =>
        {
            e.HasOne(x => x.Requester).WithMany().HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Addressee).WithMany().HasForeignKey(x => x.AddresseeId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.RequesterId, x.AddresseeId }).IsUnique();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        });

        b.Entity<Conversation>(e =>
        {
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Name).HasMaxLength(64);
        });

        b.Entity<ConversationMember>(e =>
        {
            e.HasKey(x => new { x.ConversationId, x.UserId });
            e.HasOne(x => x.Conversation).WithMany(c => c.Members).HasForeignKey(x => x.ConversationId);
            e.HasOne(x => x.User).WithMany(u => u.Memberships).HasForeignKey(x => x.UserId);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(16);
        });

        b.Entity<Message>(e =>
        {
            e.HasOne(x => x.Conversation).WithMany(c => c.Messages).HasForeignKey(x => x.ConversationId);
            e.HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ConversationId, x.Id });
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Content).HasMaxLength(4000);
            e.Property(x => x.SourceLanguage).HasMaxLength(8);
        });

        b.Entity<MessageTranslation>(e =>
        {
            e.HasOne(x => x.Message).WithMany(m => m.Translations).HasForeignKey(x => x.MessageId);
            e.HasIndex(x => new { x.MessageId, x.TargetLanguage }).IsUnique();
            e.Property(x => x.TargetLanguage).HasMaxLength(8);
            e.Property(x => x.Provider).HasMaxLength(32);
        });

        b.Entity<SavedPhrase>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
            e.HasIndex(x => x.UserId);
        });
    }
}
