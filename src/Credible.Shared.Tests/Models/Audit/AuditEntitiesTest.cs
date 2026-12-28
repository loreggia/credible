using System.Globalization;
using Credible.Shared.Models.Audit;
using Credible.Shared.Resources;

namespace Credible.Shared.Tests.Models.Audit;

public class AuditEntitiesTest
{
    /// <summary>
    /// The names are looked up by the table, so a new table needs its text.
    /// </summary>
    [Test]
    public async Task EveryTable_HasAName()
    {
        var withoutName = AuditEntities.Tables.Where(t => AuditEntityTexts.ResourceManager.GetString(t) == null);

        await Assert.That(withoutName).IsEmpty();
        await Assert.That(AuditEntities.GetName("unknown")).IsEqualTo("unknown");
    }

    [Test]
    public async Task OtherLanguage_ShowsAndSearchesItsNames_AndKeepsTheFiltersEnglishNames()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");

        await Assert.That(AuditEntities.GetName("folder")).IsEqualTo("Ordner");
        await Assert.That(AuditEntities.FindTables("ordner")).IsEquivalentTo(["Folder"]);
        await Assert.That(AuditEntities.GetTables("user group")).IsEquivalentTo(["UserGroup"]);
        await Assert.That(AuditEntities.GetTables("UserGroup")).IsEquivalentTo(["UserGroup"]);
    }
}
