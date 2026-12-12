using Credible.CLI.Commands.Secret;

namespace Credible.CLI.Tests.Commands.Secret;

public class SecretOutputTests
{
    [Test]
    [Arguments("MY_SECRET", true)]
    [Arguments("_x1", true)]
    [Arguments("1X", false)]
    [Arguments("MY-SECRET", false)]
    [Arguments("A B", false)]
    [Arguments("", false)]
    public async Task IsValidVariableName(string name, bool expected)
    {
        await Assert.That(SecretOutput.IsValidVariableName(name)).IsEqualTo(expected);
    }

    [Test]
    public async Task GitHubMask_MasksEachLine()
    {
        var result = SecretOutput.GitHubMask("line1\r\n\nli%ne2");

        await Assert.That(result).IsEqualTo("::add-mask::line1\n::add-mask::li%25ne2\n");
    }

    [Test]
    public async Task GitHubMask_EmptyValue_MasksNothing()
    {
        await Assert.That(SecretOutput.GitHubMask("")).IsEqualTo("");
    }

    [Test]
    public async Task GitHubEnv_UsesMultilineSyntax()
    {
        var result = SecretOutput.GitHubEnv("NAME", "a\nb", "EOF_1");

        await Assert.That(result).IsEqualTo("NAME<<EOF_1\na\nb\nEOF_1\n");
    }

    [Test]
    public async Task GitHubEnv_ValueContainsDelimiter_Throws()
    {
        await Assert.That(() => SecretOutput.GitHubEnv("NAME", "a\nEOF_1\nb", "EOF_1")).Throws<ArgumentException>();
    }

    [Test]
    public async Task AzureDevOpsVariable_EscapesValue()
    {
        var result = SecretOutput.AzureDevOpsVariable("NAME", "50%\r\nx;]");

        await Assert.That(result).IsEqualTo("##vso[task.setvariable variable=NAME;issecret=true]50%AZP25%0D%0Ax;]\n");
    }

    [Test]
    public async Task DotEnvLine_SingleQuotesValue()
    {
        var result = SecretOutput.DotEnvLine("NAME", "a\"b\\c$HOME${X}#d");

        await Assert.That(result).IsEqualTo("""NAME='a"b\c$HOME${X}#d'""" + "\n");
    }

    [Test]
    [Arguments("a'b", @"NAME=""a'b""")]
    [Arguments("a\"b\\c\nd", @"NAME=""a\""b\\c\nd""")]
    [Arguments("a\r\nb", @"NAME=""a\r\nb""")]
    public async Task DotEnvLine_DoubleQuotesValueThatCantBeSingleQuoted(string value, string expected)
    {
        var result = SecretOutput.DotEnvLine("NAME", value);

        await Assert.That(result).IsEqualTo(expected + "\n");
    }

    [Test]
    public async Task ShellExport_EscapesSingleQuotes()
    {
        var result = SecretOutput.ShellExport("NAME", "it's $HOME");

        await Assert.That(result).IsEqualTo("""export NAME='it'\''s $HOME'""" + "\n");
    }

    [Test]
    public async Task TeamCityParameter_EscapesValue()
    {
        var lineSeparator = (char)0x2028;
        var result = SecretOutput.TeamCityParameter("NAME", "it's [a|b]\r\n" + lineSeparator);

        await Assert.That(result).IsEqualTo("##teamcity[setParameter name='env.NAME' value='it|'s |[a||b|]|r|n|l']\n");
    }

    [Test]
    public async Task PropertiesLine_EscapesKeyAndValue()
    {
        var eAcute = (char)0xE9;
        var result = SecretOutput.PropertiesLine("a=b:c d#", "  x" + '\\' + "y\n=#" + eAcute + "\t");

        // after the escaped first space, the value's whitespace isn't leading anymore
        await Assert.That(result).IsEqualTo(@"a\=b\:c\ d\#=\  x\\y\n=#\u00e9\t" + "\n");
    }

    [Test]
    public async Task PropertiesLine_ValueStartingWithAComment_IsEscaped()
    {
        await Assert.That(SecretOutput.PropertiesLine("k", "#v!")).IsEqualTo(@"k=\#v!" + "\n");
    }
}
