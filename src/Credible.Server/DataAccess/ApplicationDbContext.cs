using Credible.Server.Authentication;
using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.DataAccess;

public class ApplicationDbContext : IdentityDbContext<UserEntity, RoleEntity, long>
{
    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;

    public ApplicationDbContext(DbContextOptions options, IClaimsPrincipalAccessor claimsPrincipalAccessor)
        : base(options)
    {
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
        SavingChanges += OnSavingChanges;
    }

    public DbSet<FolderEntity> Folders { get; set; } = null!;

    public DbSet<OneTimeTokenEntity> OneTimeTokens { get; set; } = null!;

    public DbSet<PermissionEntity> Permissions { get; set; } = null!;

    public DbSet<SecretFileEntity> SecretFiles { get; set; } = null!;

    public DbSet<SecretEntity> Secrets { get; set; } = null!;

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

        builder.Entity<FolderEntity>(t =>
        {
            t.ToTable("Folder");

            t.HasOne(f => f.Parent)
                .WithMany(f => f.Children)
                .OnDelete(DeleteBehavior.ClientCascade)
                .IsRequired(false);
        });

        builder.Entity<OneTimeTokenEntity>(t =>
        {
            t.ToTable("OneTimeToken");
        });

        builder.Entity<PermissionEntity>(t =>
        {
            t.ToTable("Permission");

            t.HasOne(p => p.Folder)
                .WithMany(f => f.Permissions)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        builder.Entity<SecretEntity>(t =>
        {
            t.ToTable("Secret");

            t.HasOne(s => s.Folder)
                .WithMany(f => f.Secrets)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        builder.Entity<SecretFileEntity>(t =>
        {
            t.ToTable("SecretFile");

            t.HasOne(f => f.Secret)
                .WithMany(s => s.Files)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        builder.Entity<TransformEntity>(t =>
        {
            t.ToTable("Transforms");
        });

        builder.Entity<TransformStepEntity>(t =>
        {
            t.ToTable("TransformSteps");

            t.HasOne(s => s.Transform)
                .WithMany(tr => tr.Steps)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        builder.Entity<UserGroupEntity>(t =>
        {
            t.ToTable("UserGroup");

            t.HasMany(g => g.Users)
                .WithMany(u => u.Groups)
                .UsingEntity(e => e.ToTable("User_UserGroup"));
        });

        builder.Entity<UserEntity>(t =>
        {
            t.HasMany(u => u.Roles)
                .WithMany(r => r.Users)
                .UsingEntity<IdentityUserRole<long>>();
        });
    }

    private void OnSavingChanges(object? sender, SavingChangesEventArgs e)
    {
        var user = _claimsPrincipalAccessor.ClaimsPrincipal.Identity?.Name ?? "Unknown user";

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is IEntity entity)
            {
                if (entry.State == EntityState.Added)
                {
                    entity.Creator = user;
                    entity.Modifier = user;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entity.Modifier = user;
                }
            }
        }
    }
}
