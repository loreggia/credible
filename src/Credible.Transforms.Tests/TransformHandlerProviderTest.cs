using Credible.Transforms.Configuration;
using Credible.Transforms.Extensions;
using Credible.Transforms.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Credible.Transforms.Tests;

public class TransformHandlerProviderTest
{
    [Test]
    [Arguments(TransformsGlobals.HandlerNames.Json, typeof(JsonTransformHandler))]
    [Arguments(TransformsGlobals.HandlerNames.Text, typeof(TextTransformHandler))]
    [Arguments(TransformsGlobals.HandlerNames.Xml, typeof(XmlTransformHandler))]
    [Arguments("keyvalue", typeof(KeyValueTransformHandler))]
    public async Task BuiltInHandlers_AreCreated(string name, Type type)
    {
        await using var services = CreateServices();

        var handler = services.GetRequiredService<ITransformHandlerProvider>().Create(name);

        await Assert.That(handler?.GetType()).IsEqualTo(type);
    }

    [Test]
    public async Task CustomHandler_IsCreatedWithDependencies_AndReused()
    {
        await using var services = CreateServices(
            o => o.Definitions.Add(new TransformHandlerDefinition("Upper", typeof(UpperTransformHandler))),
            s => s.AddSingleton(new Suffix("!"))
        );
        var provider = services.GetRequiredService<ITransformHandlerProvider>();

        var handler = provider.Create("upper");

        await Assert.That(handler).IsTypeOf<UpperTransformHandler>();
        await Assert.That(await handler!.ExecuteAsync("abc", null)).IsEqualTo("ABC!");
        await Assert.That(provider.Create("upper")).IsSameReferenceAs(handler);
    }

    [Test]
    public async Task UnknownHandler_IsNull()
    {
        await using var services = CreateServices();

        await Assert.That(services.GetRequiredService<ITransformHandlerProvider>().Create("nope")).IsNull();
    }

    [Test]
    public async Task DefinitionWithInvalidType_FailsValidation()
    {
        await using var services = CreateServices(o =>
            o.Definitions.Add(new TransformHandlerDefinition { Name = "Bad", TypeName = "Nope.Missing, Nope" })
        );

        await Assert.ThrowsAsync<OptionsValidationException>(() =>
            Task.FromResult(services.GetRequiredService<IOptions<TransformOptions>>().Value)
        );
    }

    [Test]
    public async Task DuplicateName_FailsValidation()
    {
        await using var services = CreateServices(o =>
            o.Definitions.Add(new TransformHandlerDefinition("json", typeof(TextTransformHandler)))
        );

        await Assert.ThrowsAsync<OptionsValidationException>(() =>
            Task.FromResult(services.GetRequiredService<IOptions<TransformOptions>>().Value)
        );
    }

    private static ServiceProvider CreateServices(
        Action<TransformOptions>? configureOptions = null,
        Action<IServiceCollection>? configureServices = null
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTransforms(configureOptions);
        configureServices?.Invoke(services);
        return services.BuildServiceProvider();
    }

    public sealed record Suffix(string Value);

    public sealed class UpperTransformHandler(Suffix suffix) : TransformHandler<object>
    {
        public override Task<string> ExecuteAsync(
            string input,
            object? options,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(input.ToUpperInvariant() + suffix.Value);
    }
}
