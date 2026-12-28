using System.Runtime.CompilerServices;
using Credible.Tests.Common;

namespace Credible.Server.UI.Tests;

internal static class TestSetup
{
    [ModuleInitializer]
    internal static void Initialize() => TestCulture.UseEnglish();
}
