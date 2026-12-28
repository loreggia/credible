using Credible.Server.Authentication;
using Credible.Server.Authentication.Federation;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Extensions;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Credible.Server.Tests.Features;

public abstract class FeatureTest : DbContextTest
{
    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);

        var serverAssembly = typeof(ServerGlobals).Assembly;

        services.AddFeatureHandlers(serverAssembly);
        services.AddValidatorsFromAssembly(serverAssembly);
        services.AddRouting();

        services.AddTestIdentity();
        services.AddSingleton<LinkGenerator, TestLinkGenerator>();
        services.AddSingleton<TestEmailSender>();
        services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<TestEmailSender>());
        services.AddSingleton<EmailRenderer>();

        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<ISecretValueResolver, SecretValueResolver>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<SecretExpiries>();
        services.AddSingleton<FederatedIssuerPolicy>();
    }

    protected TestEmailSender EmailSender => ServiceProvider.GetRequiredService<TestEmailSender>();

    /// <summary>
    /// The area permissions the default (normal) user gets before each test, through a role.
    /// </summary>
    protected virtual IEnumerable<AreaPermission> DefaultAreaPermissions => [];

    /// <summary>
    /// Whether the tests run as an administrator unless they switch the user.
    /// </summary>
    protected virtual bool UseAdminByDefault => false;

    private TestClaimsPrincipalAccessor ClaimsPrincipalAccessor =>
        (TestClaimsPrincipalAccessor)ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var defaults = DefaultAreaPermissions.ToList();
        if (defaults.Count > 0)
        {
            await GrantAreasAsync(defaults);
        }

        if (UseAdminByDefault)
        {
            UseAdminUser();
        }
    }

    /// <summary>
    /// Grants the current user (or <paramref name="userUid"/>) the given levels through a new role, creating the user
    /// if needed.
    /// </summary>
    /// <param name="area">The area.</param>
    /// <param name="level">The level on the area.</param>
    /// <param name="userUid">The user, the current one if not given.</param>
    protected Task<RoleEntity> GrantAreaAsync(PermissionArea area, PermissionLevel level, Guid? userUid = null) =>
        GrantAreasAsync([new AreaPermission(area, level)], userUid);

    /// <inheritdoc cref="GrantAreaAsync"/>
    /// <param name="permissions">The levels per area.</param>
    /// <param name="userUid">The user, the current one if not given.</param>
    protected async Task<RoleEntity> GrantAreasAsync(IEnumerable<AreaPermission> permissions, Guid? userUid = null)
    {
        var user = await EnsureUserAsync(userUid);

        var role = await CreateRoleAsync(permissions);
        user.Roles.Add(role);
        await DbContext.SaveChangesAsync();

        return role;
    }

    /// <summary>
    /// Gets the current user (or <paramref name="userUid"/>) from the database with its roles, creating it if needed.
    /// </summary>
    /// <param name="userUid">The user, the current one if not given.</param>
    protected async Task<UserEntity> EnsureUserAsync(Guid? userUid = null)
    {
        var uid = userUid ?? ClaimsPrincipalAccessor.UserUid;
        var user = await DbContext.Users.Include(u => u.Roles).FirstOrDefaultAsync(u => u.Uid == uid);
        if (user == null)
        {
            user = new UserEntity
            {
                Uid = uid,
                UserName = $"{uid:N}@example.com",
                NormalizedUserName = $"{uid:N}@example.com".ToUpperInvariant(),
                Email = $"{uid:N}@example.com",
                NormalizedEmail = $"{uid:N}@example.com".ToUpperInvariant(),
            };
            DbContext.Users.Add(user);
            await DbContext.SaveChangesAsync();
        }

        return user;
    }

    /// <summary>
    /// Creates a role with the given levels, without assigning it.
    /// </summary>
    /// <param name="permissions">The levels per area.</param>
    /// <param name="name">The role's name, a random one if not given.</param>
    protected async Task<RoleEntity> CreateRoleAsync(IEnumerable<AreaPermission> permissions, string? name = null)
    {
        name ??= $"Role {Guid.NewGuid():N}";
        var role = new RoleEntity
        {
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Permissions = permissions.Select(p => new RolePermissionEntity { Area = p.Area, Level = p.Level }).ToList(),
        };
        DbContext.Roles.Add(role);
        await DbContext.SaveChangesAsync();

        return role;
    }

    protected virtual void UseAdminUser(Guid? userUid = null)
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseAdminUser(userUid);
    }

    protected void UseClient(Guid? clientId = null) => ClaimsPrincipalAccessor.UseClient(clientId);

    protected virtual void UseNormalUser(Guid? userUid = null)
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseNormalUser(userUid);
    }
}

public abstract class FeatureTest<THandler> : FeatureTest
    where THandler : notnull
{
    protected THandler Handler { get; private set; } = default!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        Handler = ServiceProvider.GetRequiredService<THandler>();
    }
}
