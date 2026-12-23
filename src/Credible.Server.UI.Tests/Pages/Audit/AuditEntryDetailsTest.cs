using Credible.Server.UI.Pages.Audit;
using Credible.Shared.Models.Audit;

namespace Credible.Server.UI.Tests.Pages.Audit;

public class AuditEntryDetailsTest : UiTest
{
    private static readonly DateTimeOffset Date = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private IRenderedComponent<AuditEntryDetails> RenderDetails(string? key, params AuditField[] fields) =>
        Render<AuditEntryDetails>(p =>
            p.Add(d => d.Entry, new AuditListItem(Date, "Update", "user-1", "SecretValue", key, fields))
        );

    private static string Value(IRenderedComponent<AuditEntryDetails> component, string label) =>
        component.Find($"[data-value='{label}']").TextContent.Trim();

    [Test]
    public async Task ShowsEachField_WithItsLabel()
    {
        var component = RenderDetails(null, new AuditField("Name", "db"), new AuditField("Kind", "Value"));

        await Assert.That(component.FindAll("dt").Select(l => l.TextContent)).IsEquivalentTo(["Name", "Kind"]);
        await Assert.That(Value(component, "Name")).IsEqualTo("db");
    }

    [Test]
    public async Task ChangedField_ShowsTheOldAndNewValue()
    {
        var component = RenderDetails(null, new AuditField("Environment", "Production", "Default", Changed: true));

        await Assert.That(component.Find("[data-old]").TextContent).IsEqualTo("Default");
        await Assert.That(component.Find("[data-new]").TextContent).IsEqualTo("Production");
        await Assert.That(component.Find("[aria-label='changed to']").TextContent).IsEqualTo("→");
    }

    [Test]
    public async Task MissingValue_IsMuted()
    {
        var component = RenderDetails(
            null,
            new AuditField("Expires at", "2027-01-02T03:04:05+00:00", null, true, AuditFieldFormat.Date)
        );

        await Assert.That(component.Find("[data-old] [data-empty]").GetAttribute("aria-label")).IsEqualTo("None");
    }

    [Test]
    public async Task Date_IsInLocalTime_WithTheUtcTimeInTheTooltip()
    {
        var component = RenderDetails(
            null,
            new AuditField("Expires at", "2027-01-02T03:04:05+00:00", Format: AuditFieldFormat.Date)
        );

        var date = component.Find("[title='2027-01-02 03:04:05 UTC']");
        await Assert
            .That(date.TextContent)
            .IsEqualTo(new DateTimeOffset(2027, 1, 2, 3, 4, 5, TimeSpan.Zero).ToLocalTime().ToString("G"));
    }

    [Test]
    public async Task HiddenValue_SaysOnlyWhetherItHasOne()
    {
        var component = RenderDetails(
            null,
            new AuditField("Password hash", "***", null, true, AuditFieldFormat.Hidden),
            new AuditField("Expiry notice", "***", "***", true, AuditFieldFormat.Hidden)
        );

        await Assert.That(component.Markup).DoesNotContain("***");
        await Assert.That(component.Find("[data-value='Password hash'] [data-new]").TextContent).IsEqualTo("Hidden");
        await Assert.That(Value(component, "Expiry notice")).IsEqualTo("Changed");
    }

    [Test]
    public async Task UpdateWithoutFields_SaysSo()
    {
        var component = RenderDetails("12");

        await Assert.That(Value(component, "Changes")).IsEqualTo("Only internal values");
    }

    [Test]
    public async Task DateWithoutAnOffset_IsUtc()
    {
        var component = RenderDetails(
            null,
            new AuditField("Creation date", "2027-01-02T03:04:05", Format: AuditFieldFormat.Date)
        );

        await Assert.That(component.FindAll("[title='2027-01-02 03:04:05 UTC']").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Key_CanBeCopied()
    {
        var component = RenderDetails("12");

        await Assert.That(component.Find("[data-testid='audit-key']").TextContent).Contains("12");
        await Assert.That(component.Find("[aria-label='Copy to clipboard']")).IsNotNull();
    }

    [Test]
    public async Task HasDetails_WhenItHasFieldsOrAKey()
    {
        await Assert
            .That(AuditEntryDetails.HasDetails(new AuditListItem(Date, "Update", "u", "T", null, [])))
            .IsFalse();
        await Assert.That(AuditEntryDetails.HasDetails(new AuditListItem(Date, "Update", "u", "T", "1", []))).IsTrue();
        await Assert
            .That(
                AuditEntryDetails.HasDetails(
                    new AuditListItem(Date, "Update", "u", "T", null, [new AuditField("A", "b")])
                )
            )
            .IsTrue();
    }
}
