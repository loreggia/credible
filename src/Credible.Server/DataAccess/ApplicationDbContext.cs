using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.DataAccess;

public class ApplicationDbContext : IdentityDbContext<User, IdentityRole<long>, long>
{
    public ApplicationDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<Folder> Folders { get; set; } = null!;
    public DbSet<Permission> Permissions { get; set; } = null!;
    public DbSet<Secret> Secrets { get; set; } = null!;
    public DbSet<UserGroup> UserGroups { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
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
                .IsRequired(false);

            t.HasOne(p => p.Secret)
                .WithMany(s => s.Permissions)
                .IsRequired(false);

            t.HasOne(p => p.User)
                .WithMany(u => u.Permissions)
                .IsRequired(false);

            t.HasOne(p => p.UserGroup)
                .WithMany(u => u.Permissions)
                .IsRequired(false);
        });

        builder.Entity<Secret>(t =>
        {
            t.ToTable(nameof(Secret));

            t.HasOne(s => s.Folder)
                .WithMany(f => f.Secrets)
                .IsRequired();
        });

        builder.Entity<UserGroup>(t =>
        {
            t.ToTable(nameof(UserGroup));

            t.HasMany(g => g.Users)
                .WithMany(u => u.Groups);
        });
    }
}
