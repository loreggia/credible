using Credible.Server.UI.Pages.Clients.Components;
using Credible.Server.UI.Pages.Clients.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Pages.Clients;

public class ClientKeyInputTest : UiTest
{
    [Test]
    public async Task GeneratesByDefault()
    {
        var key = new NewClientKey();

        var component = Render<ClientKeyInput>(p => p.Add(c => c.Key, key));

        await Assert.That(component.Find("fluent-radio-group").GetAttribute("value")).IsEqualTo("generate");
        await Assert.That(component.FindAll("textarea, fluent-textarea")).IsEmpty();
        await Assert.That(key.RequestValue).IsNull();
        await Assert.That(key.IsMissing).IsFalse();
    }

    [Test]
    public async Task Paste_AsksForThePublicKey()
    {
        var key = new NewClientKey();
        var component = Render<ClientKeyInput>(p => p.Add(c => c.Key, key));

        await ChoosePasteAsync(component);
        await Assert.That(key.IsMissing).IsTrue();

        await component.Find("fluent-textarea").ChangeAsync("-----BEGIN PUBLIC KEY-----");

        await Assert.That(key.Generate).IsFalse();
        await Assert.That(key.RequestValue).IsEqualTo("-----BEGIN PUBLIC KEY-----");
        await Assert.That(key.IsMissing).IsFalse();
    }

    /// <summary>
    /// Chooses "Use my public key" in the first key input of the component.
    /// </summary>
    /// <param name="component">The rendered component with the key input.</param>
    internal static async Task ChoosePasteAsync(IRenderedComponent<IComponent> component)
    {
        // the group finds the chosen radio by its ID
        var radio = component.Find($"fluent-radio[value='{ClientKeyInput.PasteValue}']");
        await component
            .Find("fluent-radio-group")
            .TriggerEventAsync(
                "onradiochange",
                new RadioEventArgs { Id = radio.Id, Value = ClientKeyInput.PasteValue }
            );
        await component.WaitForElementAsync("fluent-textarea");
    }
}
