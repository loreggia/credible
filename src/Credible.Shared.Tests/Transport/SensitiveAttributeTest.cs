using System.Reflection;
using Credible.Shared.Transport;

namespace Credible.Shared.Tests.Transport;

public class SensitiveAttributeTest
{
    /// <summary>
    /// The server's converter and the clients only seal strings, so a sensitive value of another type would travel in
    /// plain text.
    /// </summary>
    [Test]
    public async Task SensitiveProperties_AreStrings()
    {
        var properties = typeof(SensitiveAttribute)
            .Assembly.GetTypes()
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(p => p.IsDefined(typeof(SensitiveAttribute)))
            .ToList();

        await Assert.That(properties).IsNotEmpty();
        foreach (var property in properties)
        {
            await Assert
                .That(property.PropertyType)
                .IsEqualTo(typeof(string))
                .Because($"{property.DeclaringType!.Name}.{property.Name} is sensitive");
        }
    }
}
