using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;

namespace Credible.Server.Tests.Features.Transforms;

internal static class TransformTestData
{
    public static CreateTransformRequest.TransformStep TextStep(string name, string expression, string value) =>
        new(
            name,
            TransformsGlobals.HandlerNames.Text,
            new Dictionary<string, string?> { ["Expression"] = expression, ["Value"] = value }
        );

    public static async Task<CreateTransformResponse> CreateTransformAsync(
        this IServiceProvider serviceProvider,
        string name,
        params CreateTransformRequest.TransformStep[] steps
    )
    {
        var handler = serviceProvider.GetRequiredService<CreateTransform.Handler>();
        return await handler.HandleAsync(new CreateTransformRequest(name, steps));
    }
}
