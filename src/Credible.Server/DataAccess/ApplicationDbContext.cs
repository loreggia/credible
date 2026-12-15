using System.Text.Json;
using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.DataAccess;

public class ApplicationDbContext : IdentityDbContext<UserEntity, RoleEntity, long>, IDataProtectionKeyContext
{
    public ApplicationDbContext(DbContextOptions options)
        : base(options) { }

    public DbSet<AuditEntity> Audit { get; set; } = null!;

    /// <summary>
    /// The data protection key ring, shared by all instances, e.g. for the Identity cookies.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    /// <summary>
    /// The data keys that encrypt the sensitive values, wrapped by the key-encryption key.
    /// </summary>
    public DbSet<DataKeyEntity> DataKeys { get; set; } = null!;

    public DbSet<EnvironmentEntity> Environments { get; set; } = null!;

    public DbSet<FederatedCredentialEntity> FederatedCredentials { get; set; } = null!;

    public DbSet<FolderEntity> Folders { get; set; } = null!;

    public DbSet<PermissionEntity> Permissions { get; set; } = null!;

    public DbSet<PermissionEnvironmentEntity> PermissionEnvironments { get; set; } = null!;

    public DbSet<RolePermissionEntity> RolePermissions { get; set; } = null!;

    public DbSet<SecretEntity> Secrets { get; set; } = null!;

    public DbSet<SecretValueEntity> SecretValues { get; set; } = null!;

    public DbSet<SecretValueVersionEntity> SecretValueVersions { get; set; } = null!;

    public DbSet<SettingEntity> Settings { get; set; } = null!;

    public DbSet<TokenCertificateEntity> TokenCertificates { get; set; } = null!;

    public DbSet<TransformEntity> Transforms { get; set; } = null!;

    public DbSet<TransformStepEntity> TransformSteps { get; set; } = null!;

    public DbSet<UserGroupEntity> UserGroups { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseOpenIddict();
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AuditEntity>(t =>
        {
            t.ToTable("Audit");
            t.HasKey(x => x.Id);
        });

        builder.Entity<DataKeyEntity>(t =>
        {
            t.ToTable("DataKey");
        });

        builder.Entity<EnvironmentEntity>(t =>
        {
            t.ToTable("Environment");

            t.HasIndex(e => e.NormalizedName).IsUnique();
        });

        builder.Entity<FederatedCredentialEntity>(t =>
        {
            t.ToTable("FederatedCredential");

            t.HasOne<OpenIddictEntityFrameworkCoreApplication>()
                .WithMany()
                .HasForeignKey(c => c.ApplicationId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
            t.HasIndex(c => c.ApplicationId);

            t.Property(c => c.ClaimConditions)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                    v =>
                        JsonSerializer.Deserialize<Dictionary<string, string>>(v, JsonSerializerOptions.Default)
                        ?? new(),
                    new ValueComparer<Dictionary<string, string>>(
                        (a, b) => a!.Count == b!.Count && !a.Except(b).Any(),
                        // XOR: equal dictionaries in another order have the same hash
                        v => v.Aggregate(0, (hash, pair) => hash ^ HashCode.Combine(pair.Key, pair.Value)),
                        v => new Dictionary<string, string>(v)
                    )
                )
                .HasMaxLength(4000);
        });

        builder.Entity<FolderEntity>(t =>
        {
            t.ToTable("Folder");

            t.HasOne(f => f.Parent).WithMany(f => f.Children).OnDelete(DeleteBehavior.ClientCascade).IsRequired(false);
        });

        builder.Entity<PermissionEntity>(t =>
        {
            t.ToTable("Permission");

            t.HasOne(p => p.Folder).WithMany(f => f.Permissions).OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        builder.Entity<PermissionEnvironmentEntity>(t =>
        {
            t.ToTable("PermissionEnvironment");

            t.HasKey(e => new { e.PermissionId, e.EnvironmentId });
            t.HasOne(e => e.Permission).WithMany(p => p.Environments).OnDelete(DeleteBehavior.Cascade).IsRequired();
            // not cascaded: a permission that loses its last environment would count for all of them, so deleting an
            // environment removes these rows (and such permissions) itself
            t.HasOne(e => e.Environment).WithMany().OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        builder.Entity<SecretEntity>(t =>
        {
            t.ToTable("Secret");

            t.HasOne(s => s.Folder).WithMany(f => f.Secrets).OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        builder.Entity<SecretValueEntity>(t =>
        {
            t.ToTable("SecretValue");
            // a data key can't be removed while values are encrypted with it
            t.HasOne<DataKeyEntity>().WithMany().HasForeignKey(x => x.KeyId).OnDelete(DeleteBehavior.Restrict);

            t.HasOne(v => v.Secret).WithMany(s => s.Values).OnDelete(DeleteBehavior.Cascade).IsRequired();
            t.HasOne(v => v.Environment)
                .WithMany(e => e.SecretValues)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired(false);

            // one value per secret and environment; providers that treat nulls as distinct allow several defaults
            // here, which the handlers prevent
            t.HasIndex(v => new { v.SecretId, v.EnvironmentId }).IsUnique();
        });

        builder.Entity<SecretValueVersionEntity>(t =>
        {
            t.ToTable("SecretValueVersion");
            // a data key can't be removed while values are encrypted with it
            t.HasOne<DataKeyEntity>().WithMany().HasForeignKey(x => x.KeyId).OnDelete(DeleteBehavior.Restrict);

            t.HasOne(v => v.Secret).WithMany(s => s.Versions).OnDelete(DeleteBehavior.Cascade).IsRequired();
            t.HasOne(v => v.Environment)
                .WithMany(e => e.SecretValueVersions)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired(false);

            t.HasIndex(v => new
            {
                v.SecretId,
                v.EnvironmentId,
                v.Version,
            });
        });

        builder.Entity<SettingEntity>(t =>
        {
            t.ToTable("Setting");
            // a data key can't be removed while values are encrypted with it
            t.HasOne<DataKeyEntity>().WithMany().HasForeignKey(x => x.KeyId).OnDelete(DeleteBehavior.Restrict);

            t.HasIndex(s => s.Key).IsUnique();
        });

        builder.Entity<TokenCertificateEntity>(t =>
        {
            t.ToTable("TokenCertificate");
            // a data key can't be removed while values are encrypted with it
            t.HasOne<DataKeyEntity>().WithMany().HasForeignKey(x => x.KeyId).OnDelete(DeleteBehavior.Restrict);

            t.HasIndex(c => new { c.Usage, c.Generation }).IsUnique();
        });

        builder.Entity<TransformEntity>(t =>
        {
            t.ToTable("Transforms");

            t.HasOne(tr => tr.Folder).WithMany(f => f.Transforms).OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        builder.Entity<TransformStepEntity>(t =>
        {
            t.ToTable("TransformSteps");

            t.HasOne(s => s.Transform).WithMany(tr => tr.Steps).OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        builder.Entity<RolePermissionEntity>(t =>
        {
            t.ToTable("RolePermission");

            t.HasOne(p => p.Role).WithMany(r => r.Permissions).OnDelete(DeleteBehavior.Cascade).IsRequired();
            t.HasIndex(p => new { p.RoleId, p.Area }).IsUnique();
        });

        builder.Entity<UserGroupEntity>(t =>
        {
            t.ToTable("UserGroup");

            t.HasMany(g => g.Users).WithMany(u => u.Groups).UsingEntity(e => e.ToTable("User_UserGroup"));
            t.HasMany(g => g.Roles).WithMany(r => r.UserGroups).UsingEntity(e => e.ToTable("UserGroup_Role"));
        });

        builder.Entity<UserEntity>(t =>
        {
            t.HasMany(u => u.Roles).WithMany(r => r.Users).UsingEntity<IdentityUserRole<long>>();
        });
    }
}
