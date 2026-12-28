using Credible.Server.Services;

namespace Credible.Server.Tests.Services;

public class IdentityEmailsTest
{
    [Test]
    [Arguments(1, "1 minute")]
    [Arguments(30, "30 minutes")]
    [Arguments(60, "1 hour")]
    [Arguments(24 * 60, "24 hours")]
    [Arguments(48 * 60, "48 hours")]
    [Arguments(72 * 60, "3 days")]
    [Arguments(75 * 60, "75 hours")]
    public async Task LinkLifetimeNote_UsesHoursUpToTwoDays(int minutes, string expected)
    {
        await Assert
            .That(IdentityEmails.LinkLifetimeNote(TimeSpan.FromMinutes(minutes)))
            .IsEqualTo($"The link works for {expected}.");
    }

    [Test]
    public async Task EmailChangeConfirmation_ListsBothAddresses()
    {
        var message = IdentityEmails.EmailChangeConfirmation("old@test", "new@test", "https://x", TimeSpan.FromDays(1));

        await Assert
            .That(message.Details.Select(d => (d.Label, d.Value)))
            .IsEquivalentTo([("Current address", "old@test"), ("New address", "new@test")]);
        await Assert.That(message.Notes).Contains("The link works for 24 hours.");
    }

    [Test]
    public async Task EmailChangeConfirmation_WithoutCurrentAddress_ListsTheNewOne()
    {
        var message = IdentityEmails.EmailChangeConfirmation(null, "new@test", "https://x", TimeSpan.FromDays(1));

        await Assert.That(message.Details.Single().Label).IsEqualTo("New address");
    }
}
