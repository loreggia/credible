using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Transforms;

public class TransformListTest : FeatureTest<TransformList.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Transforms, PermissionLevel.Write), new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task List_SortedFilteredIgnoringCase_AndPaged()
    {
        foreach (var name in new[] { "web.config", "Appsettings", "appsettings.dev", "other" })
        {
            await ServiceProvider.CreateTransformAsync(name);
        }

        var filtered = await Handler.HandleAsync(new TransformListRequest { Filter = "APPSETTINGS" });

        await Assert.That(filtered.TotalCount).IsEqualTo(2);
        await Assert
            .That(filtered.Items.Select(t => t.Name))
            .IsEquivalentTo(["Appsettings", "appsettings.dev"], CollectionOrdering.Matching);

        var page = await Handler.HandleAsync(new TransformListRequest { PageIndex = 1, PageSize = 2 });

        await Assert.That(page.TotalCount).IsEqualTo(4);
        await Assert
            .That(page.Items.Select(t => t.Name))
            .IsEquivalentTo(["other", "web.config"], CollectionOrdering.Matching);
    }
}
