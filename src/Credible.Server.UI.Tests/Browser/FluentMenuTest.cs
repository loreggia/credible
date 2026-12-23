using System.Text.Json;

namespace Credible.Server.UI.Tests.Browser;

/// <summary>
/// Checks the workaround in <c>FluentMenu.ts</c>, which relies on Fluent UI's internals, against Fluent UI's real
/// script: a row's menu must still open after the row was moved.
/// </summary>
public class FluentMenuTest
{
    // connects the menu to a button outside of it, as FluentMenu does with its Trigger: a button within the menu
    // (slot="trigger") isn't affected by the bug
    private const string Page = """
        <!doctype html>
        <div id="from">
          <div id="row">
            <fluent-button id="trigger">More actions</fluent-button>
            <fluent-menu id="menu"><fluent-menu-list><fluent-menu-item>Delete</fluent-menu-item></fluent-menu-list></fluent-menu>
          </div>
        </div>
        <div id="to"></div>
        <script type="module">
          const byId = (id) => document.getElementById(id);
          const settle = () => new Promise((resolve) => setTimeout(resolve, 200));

          // clicks the button, tells whether the menu opened and closes it again
          async function opens() {
            const list = document.querySelector("fluent-menu-list");
            byId("trigger").click();
            await settle();
            const isOpen = list.matches(":popover-open");
            if (isOpen) {
              list.hidePopover();
              await settle();
            }
            return isOpen;
          }

          const result = {};

          try {
            /*workaround*/
            const fluent = await import("/fluent.js");
            await fluent.beforeWebAssemblyStart({}, {});
            await customElements.whenDefined("fluent-menu");
            await settle();
            Microsoft.FluentUI.Blazor.Components.Menu.Initialize("menu", "trigger", false, null);
            await settle();

            result.beforeMove = await opens();
            byId("to").append(byId("row"));
            await settle();
            result.afterMove = await opens();
          } catch (error) {
            result.error = String(error);
          }
          await fetch("/result", { method: "POST", body: JSON.stringify(result) });
        </script>
        """;

    [Test]
    public async Task Menu_OfMovedRow_Opens(CancellationToken cancellationToken)
    {
        var result = await RunAsync(withWorkaround: true, cancellationToken);

        await Assert.That(result.Error).IsNull();
        await Assert.That(result.BeforeMove).IsTrue();
        await Assert
            .That(result.AfterMove)
            .IsTrue()
            .Because(
                "a row's \"More actions\" menu must open after the row was moved: FluentMenu.ts no longer fits Fluent UI's fluent-menu"
            );
    }

    [Test]
    public async Task Menu_OfMovedRow_WithoutWorkaround_StaysClosed(CancellationToken cancellationToken)
    {
        var result = await RunAsync(withWorkaround: false, cancellationToken);

        await Assert.That(result.Error).IsNull();
        await Assert.That(result.BeforeMove).IsTrue();
        await Assert
            .That(result.AfterMove)
            .IsFalse()
            .Because(
                "the workaround is only needed while Fluent UI has the bug: if it's fixed, remove FluentMenu.ts, its import in index.html and this test"
            );
    }

    private static async Task<MenuResult> RunAsync(bool withWorkaround, CancellationToken cancellationToken)
    {
        var json = await HeadlessBrowser.RunAsync(
            // imported before Blazor starts, as in index.html
            Page.Replace("/*workaround*/", withWorkaround ? """await import("/workaround.js");""" : ""),
            new Dictionary<string, string>
            {
                ["/fluent.js"] = "Microsoft.FluentUI.AspNetCore.Components.lib.module.js",
                ["/workaround.js"] = "js/FluentMenu.js",
            },
            cancellationToken
        );
        return JsonSerializer.Deserialize<MenuResult>(json, JsonSerializerOptions.Web)!;
    }

    /// <summary>
    /// What the page found out.
    /// </summary>
    /// <param name="BeforeMove">Whether the menu opened before its row was moved.</param>
    /// <param name="AfterMove">Whether it opened afterwards.</param>
    /// <param name="Error">What went wrong in the page.</param>
    private sealed record MenuResult(bool BeforeMove, bool AfterMove, string? Error);
}
