using Credible.Transforms.Handlers;

namespace Credible.Transforms.Tests.Handlers;

public class XmlTransformHandlerTest
{
    private const string WebConfig = """
        <?xml version="1.0" encoding="utf-8"?>
        <!-- settings -->
        <configuration>
          <appSettings>
            <add key="Db" value="old" />
            <add key="Other" value="keep" />
          </appSettings>
          <name>old</name>
        </configuration>
        """;

    private readonly XmlTransformHandler _handler = new();

    [Test]
    public async Task Attribute_IsSet_RestIsKept()
    {
        var result = await _handler.ExecuteAsync(
            WebConfig,
            new XmlTransformOptions { Path = "/configuration/appSettings/add[@key='Db']/@value", Value = "new" }
        );

        await Assert.That(result).IsEqualTo(WebConfig.Replace("value=\"old\"", "value=\"new\""));
    }

    [Test]
    public async Task Element_IsSet_AndEscaped()
    {
        var result = await _handler.ExecuteAsync(
            WebConfig,
            new XmlTransformOptions { Path = "//name", Value = "a<b>&\"c\"" }
        );

        await Assert.That(result).IsEqualTo(WebConfig.Replace("<name>old</name>", "<name>a&lt;b&gt;&amp;\"c\"</name>"));
    }

    [Test]
    public async Task EveryMatch_IsSet()
    {
        var result = await _handler.ExecuteAsync(
            WebConfig,
            new XmlTransformOptions { Path = "//add/@value", Value = "x" }
        );

        await Assert.That(result).DoesNotContain("old\"").And.DoesNotContain("keep");
    }

    [Test]
    public async Task WithoutDeclaration_IsKept()
    {
        var input = "<a>\n  <b>1</b>\n</a>";

        var result = await _handler.ExecuteAsync(input, new XmlTransformOptions { Path = "/a/b", Value = "2" });

        await Assert.That(result).IsEqualTo("<a>\n  <b>2</b>\n</a>");
    }

    [Test]
    public async Task CrLf_IsKept()
    {
        var input = "<?xml version=\"1.0\"?>\r\n<a>\r\n  <b>1</b>\r\n</a>\r\n";

        var result = await _handler.ExecuteAsync(input, new XmlTransformOptions { Path = "/a/b", Value = "2" });

        await Assert.That(result).IsEqualTo(input.Replace(">1<", ">2<"));
    }

    [Test]
    public async Task InvalidPath_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.ExecuteAsync(WebConfig, new XmlTransformOptions { Path = "//missing", Value = "x" })
        );
    }

    [Test]
    public async Task InvalidPath_Ignored_ReturnsInput()
    {
        var result = await _handler.ExecuteAsync(
            WebConfig,
            new XmlTransformOptions
            {
                Path = "//missing",
                Value = "x",
                IgnoreInvalidPath = true,
            }
        );

        await Assert.That(result).IsEqualTo(WebConfig);
    }

    [Test]
    public async Task PathNotSelectingNodes_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.ExecuteAsync(WebConfig, new XmlTransformOptions { Path = "count(//add)", Value = "x" })
        );
    }

    [Test]
    public async Task EmptyPath_ReturnsInput()
    {
        var result = await _handler.ExecuteAsync(WebConfig, new XmlTransformOptions { Value = "x" });

        await Assert.That(result).IsEqualTo(WebConfig);
    }
}
