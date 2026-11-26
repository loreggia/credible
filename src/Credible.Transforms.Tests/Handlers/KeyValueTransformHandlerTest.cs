using Credible.Transforms.Handlers;

namespace Credible.Transforms.Tests.Handlers;

public class KeyValueTransformHandlerTest
{
    private readonly KeyValueTransformHandler _handler = new();

    [Test]
    public async Task Value_IsSet_RestIsKept()
    {
        var input = "# comment\nDB=old\n\nOTHER=keep\n";

        var result = await _handler.ExecuteAsync(input, new KeyValueTransformOptions { Key = "DB", Value = "new" });

        await Assert.That(result).IsEqualTo("# comment\nDB=new\n\nOTHER=keep\n");
    }

    [Test]
    public async Task CrLfAndMissingTrailingNewline_AreKept()
    {
        var input = "A=1\r\nDB=old";

        var result = await _handler.ExecuteAsync(input, new KeyValueTransformOptions { Key = "DB", Value = "new" });

        await Assert.That(result).IsEqualTo("A=1\r\nDB=new");
    }

    [Test]
    public async Task ExportPrefixAndSpacing_AreKept()
    {
        var input = "  export DB = old\n";

        var result = await _handler.ExecuteAsync(input, new KeyValueTransformOptions { Key = "DB", Value = "new" });

        await Assert.That(result).IsEqualTo("  export DB = new\n");
    }

    [Test]
    public async Task Properties_WithColonSeparator()
    {
        var input = "! comment\ndb.url: old\n";

        var result = await _handler.ExecuteAsync(
            input,
            new KeyValueTransformOptions
            {
                Key = "db.url",
                Value = "jdbc:new",
                Separator = ":",
            }
        );

        await Assert.That(result).IsEqualTo("! comment\ndb.url: jdbc:new\n");
    }

    [Test]
    [Arguments("#DB=old\n")]
    [Arguments("! DB=old\n")]
    [Arguments("DBX=old\n")]
    [Arguments("db=old\n")]
    public async Task CommentsAndOtherKeys_AreNotMatched(string input)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.ExecuteAsync(input, new KeyValueTransformOptions { Key = "DB", Value = "new" })
        );
    }

    [Test]
    public async Task Quote_EscapesValue()
    {
        var result = await _handler.ExecuteAsync(
            "DB=old\n",
            new KeyValueTransformOptions
            {
                Key = "DB",
                Value = "a \"b\" \\c",
                Quote = true,
            }
        );

        await Assert.That(result).IsEqualTo("DB=\"a \\\"b\\\" \\\\c\"\n");
    }

    [Test]
    public async Task MissingKey_Ignore_ReturnsInput()
    {
        var result = await _handler.ExecuteAsync(
            "A=1\n",
            new KeyValueTransformOptions
            {
                Key = "DB",
                Value = "new",
                MissingKey = MissingKeyBehavior.Ignore,
            }
        );

        await Assert.That(result).IsEqualTo("A=1\n");
    }

    [Test]
    [Arguments("A=1\n", "A=1\nDB=new\n")]
    [Arguments("A=1\r\n", "A=1\r\nDB=new\r\n")]
    [Arguments("A=1", "A=1\nDB=new\n")]
    [Arguments("", "DB=new\n")]
    public async Task MissingKey_Add_AppendsLine(string input, string expected)
    {
        var result = await _handler.ExecuteAsync(
            input,
            new KeyValueTransformOptions
            {
                Key = "DB",
                Value = "new",
                MissingKey = MissingKeyBehavior.Add,
            }
        );

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task EmptyKey_ReturnsInput()
    {
        var result = await _handler.ExecuteAsync("A=1\n", new KeyValueTransformOptions { Value = "new" });

        await Assert.That(result).IsEqualTo("A=1\n");
    }
}
