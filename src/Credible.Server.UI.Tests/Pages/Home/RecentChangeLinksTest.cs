using System.Globalization;
using Credible.Server.UI.Pages.Home;
using Credible.Server.UI.Resources;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.UI.Tests.Pages.Home;

public class RecentChangeLinksTest
{
    /// <summary>
    /// A new kind needs a page in <see cref="RecentChangeLinks.Href"/>.
    /// </summary>
    [Test]
    public async Task EveryKind_LinksToAPage()
    {
        var withoutPage = Enum.GetValues<RecentChangeKind>()
            .Where(kind =>
                RecentChangeLinks.Href(
                    new RecentChange(
                        DateTimeOffset.UnixEpoch,
                        nameof(AuditType.Update),
                        kind,
                        Table: null,
                        Name: "name",
                        Exists: true,
                        FolderUid: Guid.NewGuid(),
                        ItemUid: Guid.NewGuid(),
                        SecretKind.Value,
                        UserId: "user",
                        UserName: null
                    )
                ) == null
            );

        await Assert.That(withoutPage).IsEquivalentTo(new[] { RecentChangeKind.Other });
    }

    /// <summary>
    /// The texts are looked up by the names of the change and the kind, so a new kind needs its texts.
    /// </summary>
    [Test]
    public async Task EveryKind_HasATextForEveryChange()
    {
        var withoutText =
            from kind in Enum.GetValues<RecentChangeKind>().Except([RecentChangeKind.Other])
            from type in new[] { AuditType.Create, AuditType.Update, AuditType.Delete }
            where HomeTexts.ResourceManager.GetString($"{type}{kind}", CultureInfo.InvariantCulture) == null
            select $"{type}{kind}";

        await Assert.That(withoutText).IsEmpty();
    }
}
