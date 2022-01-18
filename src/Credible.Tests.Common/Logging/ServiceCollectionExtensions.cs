using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace Credible.Tests.Common.Logging;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddXUnitLogging(this IServiceCollection services, ITestOutputHelper testOutputHelper)
    {
        return services.AddLogging(options =>
        {
            options.ClearProviders();
            options.AddXUnit(testOutputHelper);
        });
    }
}
