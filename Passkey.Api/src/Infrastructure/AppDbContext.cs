using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Passkey.Api.Domain.Entities;

namespace Passkey.Api.Infrastructure;

// DbContext = the bridge between C# objects and your PostgreSQL tables
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<PasskeyCredential> PasskeyCredentials => Set<PasskeyCredential>();
    public DbSet<AuthChallenge> AuthChallenges => Set<AuthChallenge>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // Auto-discovers all IEntityTypeConfiguration classes in this assembly
        mb.HasDefaultSchema("public");
        mb.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

// Configuration for the users table
public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users");
        b.HasKey(u => u.Id);
        b.Property(u => u.Id).HasColumnName("id");
        b.Property(u => u.Username).HasColumnName("username").HasMaxLength(100).IsRequired();
        b.Property(u => u.Email).HasColumnName("email").HasMaxLength(320).IsRequired();
        b.Property(u => u.CreatedAt).HasColumnName("created_at");
        b.HasIndex(u => u.Username).IsUnique();
        b.HasIndex(u => u.Email).IsUnique();
        // Cascade delete: deleting a user also deletes all their credentials
        b.HasMany(u => u.Credentials)
         .WithOne(c => c.User)
         .HasForeignKey(c => c.UserId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}

public class PasskeyCredentialConfiguration : IEntityTypeConfiguration<PasskeyCredential>
{
    public void Configure(EntityTypeBuilder<PasskeyCredential> b)
    {
        b.ToTable("passkey_credentials");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).HasColumnName("id");
        b.Property(c => c.UserId).HasColumnName("user_id");
        b.Property(c => c.CredentialId).HasColumnName("credential_id").IsRequired();
        b.Property(c => c.PublicKey).HasColumnName("public_key").IsRequired();
        b.Property(c => c.SignCount).HasColumnName("sign_count");
        b.Property(c => c.AaGuid).HasColumnName("aa_guid").HasMaxLength(36);
        b.Property(c => c.DeviceLabel).HasColumnName("device_label").HasMaxLength(100);
        b.Property(c => c.CreatedAt).HasColumnName("created_at");
        b.Property(c => c.LastUsedAt).HasColumnName("last_used_at");
        // Credential IDs must be globally unique across all users
        b.HasIndex(c => c.CredentialId).IsUnique();
    }
}

public class AuthChallengeConfiguration : IEntityTypeConfiguration<AuthChallenge>
{
    public void Configure(EntityTypeBuilder<AuthChallenge> b)
    {
        b.ToTable("auth_challenges");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).HasColumnName("id");
        b.Property(c => c.UserId).HasColumnName("user_id");
        b.Property(c => c.Challenge).HasColumnName("challenge").IsRequired();
        b.Property(c => c.OptionsJson).HasColumnName("options_json");
        b.Property(c => c.Type).HasColumnName("type").HasConversion<string>();
        b.Property(c => c.ExpiresAt).HasColumnName("expires_at");
        b.Property(c => c.Used).HasColumnName("used");
        // Index on expires_at makes the purge query fast (WHERE expires_at < NOW())
        b.HasIndex(c => c.ExpiresAt);
    }
}