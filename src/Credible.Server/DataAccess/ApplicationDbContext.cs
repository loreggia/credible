using Credible.Server.Authentication;
using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.DataAccess;

public class ApplicationDbContext : IdentityDbContext<User, Role, long>
{
    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;

    public ApplicationDbContext(DbContextOptions options, IClaimsPrincipalAccessor claimsPrincipalAccessor)
        : base(options)
    {
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
        SavingChanges += OnSavingChanges;
    }

    public DbSet<Folder> Folders { get; set; } = null!;

    public DbSet<Permission> Permissions { get; set; } = null!;

    public DbSet<Secret> Secrets { get; set; } = null!;

    public DbSet<UserGroup> UserGroups { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.UseCollation("NOCASE");

        base.OnModelCreating(builder);

        builder.Entity<Folder>(t =>
        {
            t.ToTable(nameof(Folder));

            t.HasOne(f => f.Parent)
                .WithMany(f => f.Children)
                .IsRequired(false);
        });

        builder.Entity<Permission>(t =>
        {
            t.ToTable(nameof(Permission));

            t.HasOne(p => p.Folder)
                .WithMany(f => f.Permissions)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired(false);

            t.HasOne(p => p.User)
                .WithMany(u => u.Permissions)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired(false);

            t.HasOne(p => p.UserGroup)
                .WithMany(u => u.Permissions)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired(false);
        });

        builder.Entity<Secret>(t =>
        {
            t.ToTable(nameof(Secret));

            t.HasOne(s => s.Folder)
                .WithMany(f => f.Secrets)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        builder.Entity<UserGroup>(t =>
        {
            t.ToTable(nameof(UserGroup));

            t.HasMany(g => g.Users)
                .WithMany(u => u.Groups);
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
