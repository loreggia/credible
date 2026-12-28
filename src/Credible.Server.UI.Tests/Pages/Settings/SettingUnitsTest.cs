using System.Globalization;
using Credible.Server.UI.Pages.Settings.Models;
using Credible.Shared.Models.Settings;

namespace Credible.Server.UI.Tests.Pages.Settings;

public class SettingUnitsTest
{
    [Test]
    [Arguments(RuntimeSettingType.Duration, "00:00:10", "10 seconds")]
    [Arguments(RuntimeSettingType.Duration, "00:01:00", "1 minute")]
    [Arguments(RuntimeSettingType.Duration, "00:01:30", "90 seconds")]
    [Arguments(RuntimeSettingType.Duration, "1.00:00:00", "1 day")]
    [Arguments(RuntimeSettingType.Duration, "00:00:00.5", "0.5 seconds")]
    [Arguments(RuntimeSettingType.ByteSize, "5242880", "5 MB")]
    [Arguments(RuntimeSettingType.ByteSize, "1536", "1536 bytes")]
    [Arguments(RuntimeSettingType.ByteSize, "1", "1 byte")]
    [Arguments(RuntimeSettingType.ByteSize, "0", "0 bytes")]
    [Arguments(RuntimeSettingType.ByteSize, "lots", "lots")]
    [Arguments(RuntimeSettingType.Integer, "5242880", "5242880")]
    [Arguments(RuntimeSettingType.Choice, "Smtp", "SMTP")]
    [Arguments(RuntimeSettingType.Choice, "SendGrid", "SendGrid")]
    [Arguments(RuntimeSettingType.Language, "de", "Deutsch")]
    [Arguments(RuntimeSettingType.Language, "eo", "eo")]
    public async Task Describe_UsesTheLargestWholeUnit(RuntimeSettingType type, string value, string expected)
    {
        await Assert.That(SettingUnits.Describe(type, value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(RuntimeSettingType.Duration, "00:01:00", "1 Minute")]
    [Arguments(RuntimeSettingType.Duration, "00:00:01.5", "1,5 Sekunden")]
    [Arguments(RuntimeSettingType.ByteSize, "5242880", "5 MB")]
    public async Task Describe_IsInTheUsersLanguage(RuntimeSettingType type, string value, string expected)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;

        await Assert.That(SettingUnits.Describe(type, value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(RuntimeSettingType.Duration, "90", "00:01:30")]
    [Arguments(RuntimeSettingType.Duration, "172800", "2.00:00:00")]
    [Arguments(RuntimeSettingType.ByteSize, "1048576", "1048576")]
    [Arguments(RuntimeSettingType.ByteSize, "102.4", "102")]
    public async Task Format_GivesTheStoredValue(RuntimeSettingType type, string value, string expected)
    {
        var number = decimal.Parse(value, CultureInfo.InvariantCulture);

        await Assert.That(SettingUnits.Format(type, number)).IsEqualTo(expected);
    }
}
