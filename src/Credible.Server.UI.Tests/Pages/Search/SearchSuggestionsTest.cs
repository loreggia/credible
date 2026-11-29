using Credible.Server.UI.Pages.Search.Models;

namespace Credible.Server.UI.Tests.Pages.Search;

public class SearchSuggestionsTest
{
    private static List<string> Labels(string? text, IReadOnlyList<string>? environments = null) =>
        SearchSuggestions.For(text, environments).Select(s => s.Label).ToList();

    [Test]
    public async Task Word_SuggestsTheOperatorsStartingWithIt()
    {
        await Assert.That(Labels("db e")).IsEquivalentTo(["env:", "expires:"]);
        await Assert.That(Labels("-T")).IsEquivalentTo(["-type:"]);
        await Assert.That(SearchSuggestions.For("db i").First().Text).IsEqualTo("db in:");
    }

    [Test]
    public async Task Operator_SuggestsItsValues()
    {
        await Assert.That(Labels("is:")).IsEquivalentTo(["is:active", "is:expiring", "is:expired", "is:revoked"]);
        await Assert.That(Labels("type:f")).IsEquivalentTo(["type:folder", "type:file"]);
        await Assert.That(SearchSuggestions.For("db -is:rev").Single().Text).IsEqualTo("db -is:revoked ");
    }

    [Test]
    public async Task Env_SuggestsTheEnvironments_QuotingSpaces()
    {
        var suggestion = SearchSuggestions.For("env:", ["production", "user acceptance"]).Last();

        await Assert.That(suggestion.Label).IsEqualTo("env:user acceptance");
        await Assert.That(suggestion.Text).IsEqualTo("env:\"user acceptance\" ");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("db ")]
    [Arguments("is:expired")]
    [Arguments("in:\"Shared con")]
    [Arguments("color:")]
    [Arguments("in:Ap")]
    [Arguments("a1")]
    public async Task Nothing_IsSuggested(string? text)
    {
        await Assert.That(Labels(text)).IsEmpty();
    }
}
