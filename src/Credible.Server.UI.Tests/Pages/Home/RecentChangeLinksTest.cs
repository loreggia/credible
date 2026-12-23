using Credible.Server.UI.Pages.Home;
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
}
