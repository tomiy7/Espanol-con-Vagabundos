using AuthService.API.Entities;
using AuthService.API.Outbox;
using Microsoft.EntityFrameworkCore;

namespace AuthService.API.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options) {}
    
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<UserToken> UserTokens => Set<UserToken>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();
        
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        modelBuilder.Entity<User>()
            .ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_Users_Role",
                    $"role IN ('{Roles.Student}', '{Roles.Professor}', '{Roles.Admin}')"
                );
                // Mejl samo malim slovima: jedinstveni IX_users_email tako vazi bez obzira na slova.
                t.HasCheckConstraint("CK_Users_EmailLowercase", "email = lower(email)");
            });
        
        modelBuilder.Entity<RefreshToken>()
            .HasIndex(u => u.Token)
            .IsUnique();
        
        modelBuilder.Entity<RefreshToken>()
            .HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<UserToken>(token =>
        {
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasIndex(t => new { t.UserId, t.Purpose });
            token.Property(t => t.Purpose).HasMaxLength(40).IsRequired();
            token.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
            token.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Isto kao outbox_messages u Groups (OutboxMessageConfiguration).
        modelBuilder.Entity<OutboxMessage>(message =>
        {
            message.ToTable("outbox_messages");
            message.HasKey(m => m.Id);
            message.Property(m => m.Id).HasColumnName("id");
            message.Property(m => m.Type).HasColumnName("type").HasMaxLength(200).IsRequired();
            message.Property(m => m.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
            message.Property(m => m.OccurredAt).HasColumnName("occurred_at").IsRequired();
            message.Property(m => m.ProcessedAt).HasColumnName("processed_at");
            message.Property(m => m.Attempts).HasColumnName("attempts").IsRequired();
            message.Property(m => m.LastError).HasColumnName("last_error").HasMaxLength(2000);
            message.HasIndex(m => m.OccurredAt)
                .HasDatabaseName("IX_outbox_messages_unprocessed")
                .HasFilter("\"processed_at\" IS NULL");
        });
    }
}