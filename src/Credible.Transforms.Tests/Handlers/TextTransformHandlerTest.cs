using Credible.Transforms.Handlers;
using static System.Environment;

namespace Credible.Transforms.Tests.Handlers;

public class TextTransformHandlerTest
{
    [Theory]
    [InlineData(null, TextTransformMode.Replace, false)]
    [InlineData(null, TextTransformMode.Replace, true)]
    [InlineData("", TextTransformMode.Replace, false)]
    [InlineData("", TextTransformMode.Replace, true)]
    [InlineData(null, TextTransformMode.RegEx, false)]
    [InlineData(null, TextTransformMode.RegEx, true)]
    [InlineData("", TextTransformMode.RegEx, false)]
    [InlineData("", TextTransformMode.RegEx, true)]
    public async Task EmptyExpression_ReturnsInput(string? expression, TextTransformMode mode, bool ignoreCase)
    {
        var handler = new TextTransformHandler();

        var input = $"Test{NewLine}Test 2";

        var result = await handler.ExecuteAsync(input, new TextTransformOptions
        {
            Expression = expression,
            IgnoreCase = ignoreCase,
            Mode = mode,
            Value = "NewValue"
        });

        Assert.Equal(input, result);
    }

    [Fact]
    public async Task NoOptions_ReturnsInput()
    {
        var handler = new TextTransformHandler();
        var input = $"Test{NewLine}Test 2";

        var result = await handler.ExecuteAsync(input, null);

        Assert.Equal(input, result);
    }

    [Fact]
    public async Task RegEx_CaseSensitive()
    {
        var handler = new TextTransformHandler();

        var result = await handler.ExecuteAsync($"Test a{NewLine}test 2{NewLine}Test B", new TextTransformOptions
        {
            Expression = "Test\\s.",
            Mode = TextTransformMode.RegEx,
            Value = "Hello",
            IgnoreCase = false
        });

        Assert.Equal($"Hello{NewLine}test 2{NewLine}Hello", result);
    }

    [Fact]
    public async Task RegEx_IgnoreCase()
    {
        var handler = new TextTransformHandler();

        var result = await handler.ExecuteAsync($"Test a{NewLine}test 2{NewLine}Test B", new TextTransformOptions
        {
            Expression = "test\\s[a-z]",
            Mode = TextTransformMode.RegEx,
            Value = "Hello",
            IgnoreCase = true
        });

        Assert.Equal($"Hello{NewLine}test 2{NewLine}Hello", result);
    }

    [Fact]
    public async Task Replace_CaseSensitive()
    {
        var handler = new TextTransformHandler();

        var result = await handler.ExecuteAsync($"Test{NewLine}test 2", new TextTransformOptions
        {
            Expression = "Test",
            Mode = TextTransformMode.Replace,
            Value = "Hello",
            IgnoreCase = false
        });

        Assert.Equal($"Hello{NewLine}test 2", result);
    }

    [Fact]
    public async Task Replace_IgnoreCase()
    {
        var handler = new TextTransformHandler();

        var result = await handler.ExecuteAsync($"Test{NewLine}test 2", new TextTransformOptions
        {
            Expression = "Test",
            Mode = TextTransformMode.Replace,
            Value = "Hello",
            IgnoreCase = true
        });

        Assert.Equal($"Hello{NewLine}Hello 2", result);
    }
}
