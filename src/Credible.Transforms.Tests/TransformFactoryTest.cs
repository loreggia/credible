using Credible.Transforms.Extensions;
using Credible.Transforms.Handlers;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Transforms.Tests;

public class TransformFactoryTest
{
    [Test]
    public async Task Create_SetsHandlersAndTypedOptions()
    {
        await using var services = CreateServices();
        var factory = services.GetRequiredService<ITransformFactory>();
        var uid = Guid.NewGuid();
        var stepUid = Guid.NewGuid();

        var transform = factory.Create(
            uid,
            "t",
            [
                new TransformStepDefinition(
                    stepUid,
                    "text",
                    "text",
                    new Dictionary<string, string?>
                    {
                        ["Expression"] = "a",
                        ["Mode"] = "RegEx",
                        ["IgnoreCase"] = "true",
                        ["Unknown"] = "ignored",
                    }
                ),
                new TransformStepDefinition(null, "json", "JSON", null),
            ]
        );

        await Assert.That(transform.Uid).IsEqualTo(uid);
        await Assert.That(transform.Name).IsEqualTo("t");
        await Assert.That(transform.Steps).Count().IsEqualTo(2);

        var text = transform.Steps[0];
        await Assert.That(text.Uid).IsEqualTo(stepUid);
        await Assert.That(text.Handler).IsTypeOf<TextTransformHandler>();
        var options = (TextTransformOptions)text.Options!;
        await Assert.That(options.Expression).IsEqualTo("a");
        await Assert.That(options.Mode).IsEqualTo(TextTransformMode.RegEx);
        await Assert.That(options.IgnoreCase).IsTrue();

        // without options the handler's defaults apply
        await Assert.That(transform.Steps[1].Handler).IsTypeOf<JsonTransformHandler>();
        await Assert.That(((JsonTransformOptions)transform.Steps[1].Options!).Indented).IsTrue();
    }

    [Test]
    public async Task Create_UnknownType_Throws()
    {
        await using var services = CreateServices();
        var factory = services.GetRequiredService<ITransformFactory>();

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            Task.FromResult(factory.Create(null, null, [new TransformStepDefinition(null, null, "Nope", null)]))
        );
    }

    private static ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTransforms();
        return services.BuildServiceProvider();
    }
}
