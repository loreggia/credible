using System.Net;
using Credible.Server.Authentication;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Folders;

public class PermissionListTest : FeatureTest
{
    public PermissionListTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task FolderUserGroupPermission()
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseAdminUser();

        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder = new FolderEntity { Name = "Test" };
        await dbContext.Folders.AddAsync(folder);

        var userGroup = new UserGroupEntity { Name = "user-group" };
        await dbContext.UserGroups.AddAsync(userGroup);

        var permission = new PermissionEntity { Folder = folder, ObjectUid = userGroup.Uid, Level = PermissionLevel.Read, Type = PermissionType.UserGroup };
        await dbContext.Permissions.AddAsync(permission);

        await dbContext.SaveChangesAsync();

        var request = new FolderPermissionListRequest(folder.Uid, null);
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var response = await mediator.Send(request);

        Assert.NotNull(response);
        Assert.Single(response.Items);
        Assert.Contains(response.Items, x => x.Type == PermissionType.UserGroup &&
                                             x.ObjectUid == userGroup.Uid &&
                                             x.Name == "user-group" &&
                                             x.Level == PermissionLevel.Read);
    }

    [Fact]
    public async Task FolderUserPermission()
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseAdminUser();

        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder = new FolderEntity { Name = "Test" };
        await dbContext.Folders.AddAsync(folder);

        var user = new UserEntity { Email = "user@test" };
        await dbContext.Users.AddAsync(user);

        var permission = new PermissionEntity { Folder = folder, ObjectUid = user.Uid, Type = PermissionType.User, Level = PermissionLevel.Read };
        await dbContext.Permissions.AddAsync(permission);

        await dbContext.SaveChangesAsync();

        var request = new FolderPermissionListRequest(folder.Uid, null);
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var response = await mediator.Send(request);

        Assert.NotNull(response);
        Assert.Contains(response.Items, x => x.Type == PermissionType.User &&
                                             x.ObjectUid == user.Uid &&
                                             x.Name == "user@test" &&
                                             x.Level == PermissionLevel.Read);
    }

    [Fact]
    public async Task InvalidFolderUid()
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseAdminUser();

        var request = new FolderPermissionListRequest(Guid.NewGuid(), null);
        var mediator = ServiceProvider.GetRequiredService<IMediator>();

        var exception = await Assert.ThrowsAsync<ApiException>(() => mediator.Send(request));
        Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddOpenIddict(options => options.AddCore().UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>());
        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();
    }
}
