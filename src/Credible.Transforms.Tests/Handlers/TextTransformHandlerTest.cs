using Credible.Transforms.Handlers;
using static System.Environment;

namespace Credible.Transforms.Tests.Handlers;

public class TextTransformHandlerTest
{
    [Test]
    [Arguments(null, TextTransformMode.Replace, false)]
    [Arguments(null, TextTransformMode.Replace, true)]
    [Arguments("", TextTransformMode.Replace, false)]
    [Arguments("", TextTransformMode.Replace, true)]
    [Arguments(null, TextTransformMode.RegEx, false)]
    [Arguments(null, TextTransformMode.RegEx, true)]
    [Arguments("", TextTransformMode.RegEx, false)]
    [Arguments("", TextTransformMode.RegEx, true)]
    public async Task EmptyExpression_ReturnsInput(string? expression, TextTransformMode mode, bool ignoreCase)
    {
        var handler = new TextTransformHandler();

        var input = $"Test{NewLine}Test 2";

        var result = await handler.ExecuteAsync(
            input,
            new TextTransformOptions
            {
                Expression = expression,
                IgnoreCase = ignoreCase,
                Mode = mode,
                Value = "NewValue",
            }
        );

        await Assert.That(result).IsEqualTo(input);
    }

    [Test]
    public async Task NoOptions_ReturnsInput()
    {
        var handler = new TextTransformHandler();
        var input = $"Test{NewLine}Test 2";

        var result = await handler.ExecuteAsync(input, null);

        await Assert.That(result).IsEqualTo(input);
    }

    [Test]
    public async Task RegEx_CaseSensitive()
    {
        var handler = new TextTransformHandler();

        var result = await handler.ExecuteAsync(
            $"Test a{NewLine}test 2{NewLine}Test B",
            new TextTransformOptions
            {
                Expression = "Test\\s.",
                Mode = TextTransformMode.RegEx,
                Value = "Hello",
                IgnoreCase = false,
            }
        );

        await Assert.That(result).IsEqualTo($"Hello{NewLine}test 2{NewLine}Hello");
    }

    [Test]
    public async Task RegEx_IgnoreCase()
    {
        var handler = new TextTransformHandler();

        var result = await handler.ExecuteAsync(
            $"Test a{NewLine}test 2{NewLine}Test B",
            new TextTransformOptions
            {
                Expression = "test\\s[a-z]",
                Mode = TextTransformMode.RegEx,
                Value = "Hello",
                IgnoreCase = true,
            }
        );

        await Assert.That(result).IsEqualTo($"Hello{NewLine}test 2{NewLine}Hello");
    }

    [Test]
    public async Task Replace_CaseSensitive()
    {
        var handler = new TextTransformHandler();

        var result = await handler.ExecuteAsync(
            $"Test{NewLine}test 2",
            new TextTransformOptions
            {
                Expression = "Test",
                Mode = TextTransformMode.Replace,
                Value = "Hello",
                IgnoreCase = false,
            }
        );

        await Assert.That(result).IsEqualTo($"Hello{NewLine}test 2");
    }

    [Test]
    public async Task Replace_IgnoreCase()
    {
        var handler = new TextTransformHandler();

        var result = await handler.ExecuteAsync(
            $"Test{NewLine}test 2",
            new TextTransformOptions
            {
                Expression = "Test",
                Mode = TextTransformMode.Replace,
                Value = "Hello",
                IgnoreCase = true,
            }
        );

        await Assert.That(result).IsEqualTo($"Hello{NewLine}Hello 2");
    }

    [Test]
    public async Task RegEx_CatastrophicBacktracking_IsStopped()
    {
        var handler = new TextTransformHandler(TimeSpan.FromMilliseconds(100));
        var options = new TextTransformOptions
        {
            Expression = "^(a+)+$",
            Mode = TextTransformMode.RegEx,
            Value = "x",
        };

        // without a timeout this takes far longer than the test
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(new string('a', 40) + "!", options)
        );

        await Assert.That(exception!.Message).Contains("took longer than 0.1s");
    }
}
