using System.Runtime.CompilerServices;

namespace Credible.Shared.Tests;

internal static class TestSetup
{
    [ModuleInitializer]
    internal static void Initialize() => TestCulture.UseEnglish();
}
