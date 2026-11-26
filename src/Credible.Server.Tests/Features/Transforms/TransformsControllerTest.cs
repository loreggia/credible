using System.Reflection;
using Credible.Server.Features.Transforms;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Tests.Features.Transforms;

public class TransformsControllerTest
{
    [Test]
    [Arguments(nameof(TransformsController.CreateAsync), true)]
    [Arguments(nameof(TransformsController.UpdateAsync), true)]
    [Arguments(nameof(TransformsController.DeleteAsync), true)]
    [Arguments(nameof(TransformsController.GetAsync), true)]
    [Arguments(nameof(TransformsController.GetHandlersAsync), true)]
    [Arguments(nameof(TransformsController.GetListAsync), false)]
    public async Task Action_RequiresAdminScope(string action, bool requiresAdminScope)
    {
        var method = typeof(TransformsController).GetMethods().Single(m => m.Name == action);

        await Assert.That(RequiresAdminScope(method)).IsEqualTo(requiresAdminScope);
    }

    [Test]
    public async Task ExecuteAndPreview_OnlyPreviewRequiresAdminScope()
    {
        // both are named ExecuteAsync, told apart by their request type
        var methods = typeof(TransformsController)
            .GetMethods()
            .Where(m => m.Name == nameof(TransformsController.ExecuteAsync))
            .ToDictionary(m => m.GetParameters().Single(p => p.Name == "request").ParameterType.Name);

        await Assert.That(RequiresAdminScope(methods["ExecuteTransformRequest"])).IsFalse();
        await Assert.That(RequiresAdminScope(methods["ExecuteTransformPreviewRequest"])).IsTrue();
    }

    private static bool RequiresAdminScope(MethodInfo method) =>
        method.GetCustomAttributes<AuthorizeAttribute>().Any(a => a.Policy == ServerGlobals.Policies.AdminScope);
}
