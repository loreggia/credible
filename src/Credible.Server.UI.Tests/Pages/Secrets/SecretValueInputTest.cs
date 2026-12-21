using Credible.Server.UI.Pages.Secrets.Components;

namespace Credible.Server.UI.Tests.Pages.Secrets;

/// <summary>
/// A masked value shows a fixed number of dots, whatever its length. An empty value typed while masked is hidden with
/// a font set inside the text area's shadow DOM; Fluent sets it only when the text area is first rendered, so
/// showing and hiding the value renders a new text area.
/// </summary>
public class SecretValueInputTest : UiTest
{
    private const string ApplyShadowStyle = "Microsoft.FluentUI.Blazor.Utilities.Attributes.applyShadowStyle";

    [Test]
    [Arguments("a")]
    [Arguments("a much longer secret value")]
    public async Task IsMaskedAtFirst_WithAFixedNumberOfDots(string value)
    {
        var component = RenderInput(value);

        var textArea = component.Find("fluent-textarea");
        await Assert.That(textArea.GetAttribute("value")).IsEqualTo(SecretValueInput.FixedMask);
        await Assert.That(textArea.HasAttribute("readonly")).IsTrue();
        await Assert.That(component.FindAll("[aria-label='Show value']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Show_RendersTheValue_AndHideMasksItAgain()
    {
        var component = RenderInput("secret");

        await FindByLabel(component, "Show value").ClickAsync(new());

        var textArea = component.Find("fluent-textarea");
        await Assert.That(textArea.GetAttribute("value")).IsEqualTo("secret");
        await Assert.That(textArea.HasAttribute("readonly")).IsFalse();
        await Assert.That(MaskCount()).IsEqualTo(0);

        await FindByLabel(component, "Hide value").ClickAsync(new());

        await Assert
            .That(component.Find("fluent-textarea").GetAttribute("value"))
            .IsEqualTo(SecretValueInput.FixedMask);
    }

    [Test]
    public async Task EmptyValue_CanBeTypedWhileMasked_AndStaysEditable()
    {
        var value = "";
        var component = Render<SecretValueInput>(p =>
            p.Add(x => x.Value, value)
                .Add(x => x.ValueChanged, v => value = v ?? "")
                .Add(x => x.ValueExpression, () => value)
        );

        await Assert.That(component.Find("fluent-textarea").HasAttribute("readonly")).IsFalse();
        await Assert.That(MaskCount()).IsEqualTo(1);

        await component.Find("fluent-textarea").ChangeAsync("typed");
        component.Render(p => p.Add(x => x.Value, value));

        var textArea = component.Find("fluent-textarea");
        await Assert.That(value).IsEqualTo("typed");
        await Assert.That(textArea.HasAttribute("readonly")).IsFalse();
        await Assert.That(textArea.GetAttribute("value")).IsEqualTo("typed");
    }

    private IRenderedComponent<SecretValueInput> RenderInput(string value) =>
        Render<SecretValueInput>(p => p.Add(x => x.Value, value).Add(x => x.ValueExpression, () => value));

    private int MaskCount() =>
        Context.JSInterop.Invocations.Count(i =>
            i.Identifier == ApplyShadowStyle && i.Arguments.Any(a => a?.ToString()?.Contains("text-security") == true)
        );
}
