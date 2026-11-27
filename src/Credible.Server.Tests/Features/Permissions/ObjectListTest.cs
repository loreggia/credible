using Credible.Server.Features.Clients;
using Credible.Server.Features.Permissions;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Permissions;

public class ObjectListTest : FeatureTest<ObjectList.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task List_ContainsUsersGroupsAndClients_SortedByName()
    {
        var (user, group, client) = await CreateObjectsAsync();

        var response = await Handler.HandleAsync(new ObjectListRequest());

        await Assert.That(response.TotalCount).IsEqualTo(3);
        await Assert
            .That(response.Items)
            .IsEquivalentTo(
                [
                    new ObjectListItem(PermissionType.Client, Guid.Parse(client.Id), "Build agent"),
                    new ObjectListItem(PermissionType.UserGroup, group.Uid, "Developers"),
                    new ObjectListItem(PermissionType.User, user.Uid, "user@localhost"),
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(response.Items[0].Name).IsEqualTo("Build agent");
    }

    [Test]
    public async Task List_Filtered_TotalCountIsFiltered()
    {
        var (_, group, _) = await CreateObjectsAsync();

        var response = await Handler.HandleAsync(new ObjectListRequest { Filter = "DEVELOP" });

        await Assert.That(response.TotalCount).IsEqualTo(1);
        await Assert.That(response.Items.Single().Uid).IsEqualTo(group.Uid);
    }

    [Test]
    public async Task List_Paged()
    {
        await CreateObjectsAsync();

        var response = await Handler.HandleAsync(new ObjectListRequest { PageIndex = 1, PageSize = 2 });

        await Assert.That(response.TotalCount).IsEqualTo(3);
        await Assert.That(response.Items.Single().Name).IsEqualTo("user@localhost");
    }

    private async Task<(CreateUserResponse, CreateUserGroupResponse, CreateClientResponse)> CreateObjectsAsync()
    {
        var user = await ServiceProvider
            .GetRequiredService<CreateUser.Handler>()
            .HandleAsync(new CreateUserRequest("user@localhost", false, null));
        var group = await ServiceProvider
            .GetRequiredService<CreateUserGroup.Handler>()
            .HandleAsync(new CreateUserGroupRequest("Developers", null));
        var client = await ServiceProvider
            .GetRequiredService<CreateClient.Handler>()
            .HandleAsync(new CreateClientRequest("Build agent"));
        return (user, group, client);
    }
}
