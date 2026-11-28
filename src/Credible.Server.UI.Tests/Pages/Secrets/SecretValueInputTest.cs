using Credible.Server.UI.Pages.Secrets.Components;

namespace Credible.Server.UI.Tests.Pages.Secrets;

/// <summary>
/// The value is masked with a font set inside the text area's shadow DOM. Fluent sets it only when the text area is
/// first rendered, so showing and hiding the value renders a new text area.
/// </summary>
public class SecretValueInputTest : UiTest
{
    private const string ApplyShadowStyle = "Microsoft.FluentUI.Blazor.Utilities.Attributes.applyShadowStyle";

    [Test]
    public async Task IsMaskedAtFirst()
    {
        var component = RenderInput();

        await Assert.That(MaskCount()).IsEqualTo(1);
        await Assert.That(component.FindAll("[aria-label='Show value']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Show_RendersTheValueWithoutTheMask_AndHideMasksItAgain()
    {
        var component = RenderInput();
        var maskedId = component.Find("fluent-textarea").Id;

        await FindByLabel(component, "Show value").ClickAsync(new());

        var shownId = component.Find("fluent-textarea").Id;
        await Assert.That(shownId)!.IsNotEqualTo(maskedId);
        await Assert.That(MaskCount()).IsEqualTo(1);
        await Assert.That(component.Find("fluent-textarea").GetAttribute("value")).IsEqualTo("secret");

        await FindByLabel(component, "Hide value").ClickAsync(new());

        await Assert.That(component.Find("fluent-textarea").Id)!.IsNotEqualTo(shownId);
        await Assert.That(MaskCount()).IsEqualTo(2);
    }

    private IRenderedComponent<SecretValueInput> RenderInput()
    {
        var value = "secret";
        return Render<SecretValueInput>(p => p.Add(x => x.Value, value).Add(x => x.ValueExpression, () => value));
    }

    private int MaskCount() =>
        Context.JSInterop.Invocations.Count(i =>
            i.Identifier == ApplyShadowStyle && i.Arguments.Any(a => a?.ToString()?.Contains("text-security") == true)
        );
}
