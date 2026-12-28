using System.Globalization;
using Credible.Shared.Models.Search;

namespace Credible.Shared.Tests.Models.Search;

public class SearchQueryParserTest
{
    [Test]
    public async Task Parse_SplitsWordsAndOperators()
    {
        var query = SearchQueryParser.Parse("db  is:Expiring   env:production web");

        await Assert.That(query.Terms).IsEquivalentTo(["db", "web"]);
        await Assert
            .That(query.Filters)
            .IsEquivalentTo([new SearchFilter("is", "expiring"), new SearchFilter("env", "production")]);
    }

    [Test]
    public async Task Parse_QuotedValues_KeepTheirSpaces()
    {
        var query = SearchQueryParser.Parse("in:\"Shared configs/Web\" \"api key\" by:\"Jane Doe\"");

        await Assert.That(query.Terms).IsEquivalentTo(["api key"]);
        await Assert.That(query.GetValue("in")).IsEqualTo("Shared configs/Web");
        await Assert.That(query.GetValue("by")).IsEqualTo("Jane Doe");
    }

    [Test]
    public async Task Parse_LeadingDash_NegatesOperators_ButNotWords()
    {
        var query = SearchQueryParser.Parse("-is:revoked -type:file -word - ");

        await Assert
            .That(query.Filters)
            .IsEquivalentTo([new SearchFilter("is", "revoked", true), new SearchFilter("type", "file", true)]);
        await Assert.That(query.Terms).IsEquivalentTo(["-word", "-"]);
        await Assert.That(query.GetValue("is")).IsNull();
    }

    [Test]
    public async Task Parse_ColonInQuotesOrAfterNonLetters_IsAWord()
    {
        var query = SearchQueryParser.Parse("\"http://host\" a1:b");

        await Assert.That(query.Terms).IsEquivalentTo(["http://host", "a1:b"]);
        await Assert.That(query.Filters).IsEmpty();
    }

    [Test]
    public async Task Parse_InPath_DropsOuterSlashes()
    {
        await Assert.That(SearchQueryParser.Parse("in:/Apps/Web/").GetValue("in")).IsEqualTo("Apps/Web");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Parse_Blank_IsEmpty(string? text)
    {
        await Assert.That(SearchQueryParser.Parse(text).IsEmpty).IsTrue();
    }

    [Test]
    [Arguments("color:red", "Unknown operator 'color:'. Use type:, in:, env:, is:, expires:, updated:, by:.")]
    [Arguments(
        "type:car",
        "Unknown value 'car' of 'type:'. Use folder, secret, value, file, transform, user, group, client, role."
    )]
    [Arguments("is:", "'is:' needs a value.")]
    [Arguments("in:/", "'in:' needs a folder path.")]
    [Arguments(
        "expires:14d",
        "Invalid value '14d' of 'expires:'. Use '<' or '>' and a date (2027-01-31) or a duration (12h, 14d, 2w)."
    )]
    [Arguments(
        "updated:<2027-13-01",
        "Invalid value '<2027-13-01' of 'updated:'. Use '<' or '>' and a date (2027-01-31) or a duration (12h, 14d, 2w)."
    )]
    [Arguments("db \"open", "A quote isn't closed.")]
    public async Task TryParse_Invalid_GivesTheReason(string text, string error)
    {
        var valid = SearchQueryParser.TryParse(text, out var query, out var reason);

        await Assert.That(valid).IsFalse();
        await Assert.That(reason).IsEqualTo(error);
        await Assert.That(query.IsEmpty).IsTrue();
        await Assert.That(() => SearchQueryParser.Parse(text)).Throws<FormatException>();
    }

    [Test]
    public async Task TryParse_Invalid_GivesTheReasonInTheUsersLanguage()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");

        SearchQueryParser.TryParse("is:", out _, out var reason);

        await Assert.That(reason).IsEqualTo("„is:“ benötigt einen Wert.");
    }

    [Test]
    [Arguments("db is:expired")]
    [Arguments("\"api key\" in:\"Shared configs\" -type:file")]
    [Arguments("\"-dash\" \"a:b\" expires:<14d")]
    public async Task ToString_ParsesToTheSameQuery(string text)
    {
        var query = SearchQueryParser.Parse(text);
        var again = SearchQueryParser.Parse(query.ToString());

        await Assert.That(query.ToString()).IsEqualTo(text);
        await Assert.That(again.Terms).IsEquivalentTo(query.Terms);
        await Assert.That(again.Filters).IsEquivalentTo(query.Filters);
    }

    [Test]
    public async Task With_ReplacesTheOperator_AndKeepsNegatedOnes()
    {
        var query = SearchQueryParser.Parse("db is:expired -is:revoked");

        await Assert.That(query.With("is", "expiring").ToString()).IsEqualTo("db -is:revoked is:expiring");
        await Assert.That(query.With("is", null).ToString()).IsEqualTo("db -is:revoked");
        await Assert
            .That(query.With("in", "Shared configs").ToString())
            .IsEqualTo("db is:expired -is:revoked in:\"Shared configs\"");
        await Assert.That(query.WithTerms(["api"]).ToString()).IsEqualTo("api is:expired -is:revoked");
    }
}

public class SearchComparisonTest
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Test]
    [Arguments("<14d", 10, true)]
    [Arguments("<14d", 20, false)]
    [Arguments("<14d", -5, true)]
    [Arguments(">2w", 20, true)]
    [Arguments("<36h", 1, true)]
    [Arguments("<36h", 2, false)]
    public async Task Future_ComparesTheTimeFromNow(string value, int days, bool matches)
    {
        SearchComparison.TryParse(value, out var comparison);

        await Assert.That(comparison!.Value.Matches(Now.AddDays(days), Now, isPast: false)).IsEqualTo(matches);
    }

    [Test]
    [Arguments("<30d", -10, true)]
    [Arguments("<30d", -40, false)]
    [Arguments(">30d", -40, true)]
    public async Task Past_ComparesTheTimeAgo(string value, int days, bool matches)
    {
        SearchComparison.TryParse(value, out var comparison);

        await Assert.That(comparison!.Value.Matches(Now.AddDays(days), Now, isPast: true)).IsEqualTo(matches);
    }

    [Test]
    public async Task Dates_CompareInUtc()
    {
        SearchComparison.TryParse("<2026-12-01", out var before);
        SearchComparison.TryParse(">2026-12-01", out var after);
        var date = new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero);

        await Assert.That(before!.Value.Matches(date, Now, isPast: true)).IsTrue();
        await Assert.That(after!.Value.Matches(date, Now, isPast: false)).IsFalse();
    }

    [Test]
    [Arguments("14d")]
    [Arguments("<")]
    [Arguments("<d")]
    [Arguments("<14x")]
    [Arguments("<-3d")]
    [Arguments("<999999d")]
    public async Task Invalid_IsRejected(string value)
    {
        await Assert.That(SearchComparison.TryParse(value, out _)).IsFalse();
    }
}
