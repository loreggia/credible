using Credible.Server.Features.Transforms;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Credible.Transforms.Extensions;
using Microsoft.Extensions.Configuration;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Transforms;

public class TransformHandlerListTest : FeatureTest<TransformHandlerList.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Transforms, PermissionLevel.Write), new(PermissionArea.Folders, PermissionLevel.Write)];

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddTransforms();
    }

    [Test]
    public async Task List_ContainsAllHandlersWithTheirOptions()
    {
        var response = await Handler.HandleAsync(new TransformHandlerListRequest());
        var handlers = response.Items.ToDictionary(h => h.Name);

        await Assert.That(handlers.Keys.Order()).IsEquivalentTo(["JSON", "KeyValue", "Text", "XML"]);

        var keyValueOptions = handlers["KeyValue"].Options!.ToDictionary(o => o.Name);
        await Assert.That(keyValueOptions["Quote"].Type).IsEqualTo(OptionType.Boolean);
        await Assert
            .That(keyValueOptions["MissingKey"].EnumValues!.Select(v => v.Name))
            .IsEquivalentTo(["Fail", "Ignore", "Add"], CollectionOrdering.Matching);

        var xmlOptions = handlers["XML"].Options!.Select(o => o.Name);
        await Assert.That(xmlOptions).IsEquivalentTo(["IgnoreInvalidPath", "Path", "Value"]);
    }

    [Test]
    public async Task List_Filtered_TotalCountIsFiltered()
    {
        var response = await Handler.HandleAsync(new TransformHandlerListRequest { Filter = "x" });

        await Assert
            .That(response.Items.Select(h => h.Name))
            .IsEquivalentTo(["Text", "XML"], CollectionOrdering.Matching);
        await Assert.That(response.TotalCount).IsEqualTo(2);
    }
}
