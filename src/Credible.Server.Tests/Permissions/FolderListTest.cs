using System.Net;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Permissions;

public class FolderListTest : FeatureTest
{
    public FolderListTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task FolderUserGroupPermission()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder = new Folder { Name = "Test" };
        await dbContext.Folders.AddAsync(folder);
        var userGroup = new UserGroup { Name = "user-group" };
        await dbContext.UserGroups.AddAsync(userGroup);
        var permission = new Permission { Folder = folder, UserGroup = userGroup, Level = PermissionLevel.Read };
        await dbContext.Permissions.AddAsync(permission);
        await dbContext.SaveChangesAsync();

        var request = new FolderPermissionListRequest(folder.Uid);
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var response = await mediator.Send(request);

        Assert.NotNull(response);
        Assert.Contains(response.Items, x => x.Type == PermissionType.UserGroup &&
                                             x.ObjectUid == userGroup.Uid &&
                                             x.Name == "user-group" &&
                                             x.Level == PermissionLevel.Read);
    }

    [Fact]
    public async Task FolderUserPermission()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder = new Folder { Name = "Test" };
        await dbContext.Folders.AddAsync(folder);
        var user = new User { Email = "user@test" };
        await dbContext.Users.AddAsync(user);
        var permission = new Permission { Folder = folder, User = user, Level = PermissionLevel.Read };
        await dbContext.Permissions.AddAsync(permission);
        await dbContext.SaveChangesAsync();

        var request = new FolderPermissionListRequest(folder.Uid);
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var response = await mediator.Send(request);

        Assert.NotNull(response);
        Assert.Contains(response.Items, x => x.Type == PermissionType.User &&
                                             x.ObjectUid == user.Uid &&
                                             x.Name == "user@test" &&
                                             x.Level == PermissionLevel.Read);
    }

    [Fact]
    public async Task InheritPermissions()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder1 = new Folder { Name = "folder-1" };
        await dbContext.Folders.AddAsync(folder1);
        var folder2 = new Folder { Name = "folder-2", Parent = folder1 };
        await dbContext.Folders.AddAsync(folder2);
        var userGroup = new UserGroup { Name = "user-group" };
        await dbContext.UserGroups.AddAsync(userGroup);
        var permission = new Permission { Folder = folder1, UserGroup = userGroup, Level = PermissionLevel.Write };
        await dbContext.Permissions.AddAsync(permission);
        await dbContext.SaveChangesAsync();

        var request = new FolderPermissionListRequest(folder2.Uid);
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var response = await mediator.Send(request);

        Assert.NotNull(response);
        Assert.Contains(response.Items, x => x.Type == PermissionType.UserGroup &&
                                             x.ObjectUid == userGroup.Uid &&
                                             x.Name == "user-group" &&
                                             x.Level == PermissionLevel.Write);
    }

    [Fact]
    public async Task InvalidFolderUid()
    {
        var request = new FolderPermissionListRequest(Guid.Empty);
        var mediator = ServiceProvider.GetRequiredService<IMediator>();

        var exception = await Assert.ThrowsAsync<ApiException>(() => mediator.Send(request));
        Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
    }

    [Fact]
    public async Task MergeInheritedPermissions()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder1 = new Folder { Name = "folder-1" };
        await dbContext.Folders.AddAsync(folder1);
        var folder2 = new Folder { Name = "folder-2", Parent = folder1 };
        await dbContext.Folders.AddAsync(folder2);
        var userGroup = new UserGroup { Name = "user-group" };
        await dbContext.UserGroups.AddAsync(userGroup);
        var permission1 = new Permission { Folder = folder1, UserGroup = userGroup, Level = PermissionLevel.Write };
        await dbContext.Permissions.AddAsync(permission1);
        var permission2 = new Permission { Folder = folder2, UserGroup = userGroup, Level = PermissionLevel.Deny };
        await dbContext.Permissions.AddAsync(permission2);
        await dbContext.SaveChangesAsync();

        var request = new FolderPermissionListRequest(folder2.Uid);
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var response = await mediator.Send(request);

        Assert.NotNull(response);
        Assert.DoesNotContain(response.Items, x => x.Type == PermissionType.UserGroup &&
                                                   x.ObjectUid == userGroup.Uid &&
                                                   x.Name == "user-group" &&
                                                   x.Level == PermissionLevel.Deny);
        Assert.Contains(response.Items, x => x.Type == PermissionType.UserGroup &&
                                             x.ObjectUid == userGroup.Uid &&
                                             x.Name == "user-group" &&
                                             x.Level == PermissionLevel.Deny);
    }
}
