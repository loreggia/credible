using Credible.Server.UI.Components;
using Credible.Shared.Models;

namespace Credible.Server.UI.Tests.Components;

/// <summary>
/// The error panel of dialogs shows the server's message and its validation errors.
/// </summary>
public class FormErrorTest : UiTest
{
    [Test]
    [Arguments("a<b")]
    [Arguments("<b>ü</b> & <img src=x onerror=alert(1)>")]
    public async Task ShowsMarkupAsText(string text)
    {
        var component = Render<FormError>(parameters =>
            parameters.Add(c => c.Error, new ErrorResponse($"Name: {text}", new ErrorDetail($"Detail: {text}", "Name")))
        );

        await Assert.That(FormErrorText(component)!).Contains($"Name: {text}");
        await Assert.That(FormErrorText(component)!).Contains($"Detail: {text}");
    }

    [Test]
    public async Task NoError_ShowsNothing()
    {
        var component = Render<FormError>();

        await Assert.That(FormErrorText(component)).IsNull();
    }

    [Test]
    public async Task Error_ShowsTheMessage()
    {
        var component = Render<FormError>(p => p.Add(c => c.Error, new ErrorResponse("A file secret needs a file.")));

        await Assert.That(FormErrorText(component)).IsEqualTo("A file secret needs a file.");
        await Assert.That(component.FindAll("li")).IsEmpty();
    }

    [Test]
    public async Task ValidationErrors_AreListed()
    {
        var error = new ErrorResponse(
            "Invalid request",
            new ErrorDetail("'Name' must not be empty.", "Name"),
            new ErrorDetail("'Value' is too long.", "Value")
        );

        var component = Render<FormError>(p => p.Add(c => c.Error, error));

        await Assert.That(FormErrorText(component)).StartsWith("Invalid request");
        await Assert
            .That(component.FindAll("li").Select(li => li.TextContent.Trim()))
            .IsEquivalentTo(["'Name' must not be empty.", "'Value' is too long."]);
    }

    [Test]
    public async Task NewError_IsFocused()
    {
        var component = Render<FormError>(p => p.Add(c => c.Error, new ErrorResponse("first")));
        component.Render(p => p.Add(c => c.Error, new ErrorResponse("second")));

        // once per error, so that it scrolls into view and screen readers read it
        await Assert.That(Context.JSInterop.Invocations.Count(i => i.Identifier.EndsWith("focus"))).IsEqualTo(2);
    }
}
