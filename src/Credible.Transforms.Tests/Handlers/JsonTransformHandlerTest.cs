using System.Globalization;
using Credible.Transforms.Handlers;

namespace Credible.Transforms.Tests.Handlers;

public class JsonTransformHandlerTest
{
    [Test]
    [Arguments(null)]
    [Arguments("")]
    public async Task EmptyPath_ReturnsInput(string? expression)
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property\":123}";

        var result = await handler.ExecuteAsync(
            input,
            new JsonTransformOptions { Path = expression, Value = "NewValue" }
        );

        await Assert.That(result).IsEqualTo(input);
    }

    [Test]
    public async Task NoOptions_ReturnsInput()
    {
        var handler = new JsonTransformHandler();

        var result = await handler.ExecuteAsync("{}", null);

        await Assert.That(result).IsEqualTo("{}");
    }

    [Test]
    public async Task SetNumber_DoesNotDependOnTheCulture()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        var options = new JsonTransformOptions
        {
            Path = "Property",
            Value = "3.5",
            Type = JsonValueType.Number,
            Indented = false,
        };

        var result = await new JsonTransformHandler().ExecuteAsync("{\"Property\":1}", options);

        await Assert.That(result).IsEqualTo("{\"Property\":3.5}");
    }

    [Test]
    public async Task SetArrayProperty()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property1\":false,\"Property2\":null}";
        var options = new JsonTransformOptions
        {
            Path = "Property2",
            Value = "[true,{\"Property\":\"Value\"},10]",
            Type = JsonValueType.Array,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property1\":false,\"Property2\":[true,{\"Property\":\"Value\"},10]}");
    }

    [Test]
    public async Task SetArrayPropertyToNull()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property\":{}}";
        var options = new JsonTransformOptions
        {
            Path = "Property",
            Value = null,
            Type = JsonValueType.Array,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property\":null}");
    }

    [Test]
    public async Task SetBooleanProperty()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property1\":false,\"Property2\":123}";
        var options = new JsonTransformOptions
        {
            Path = "Property1",
            Value = "true",
            Type = JsonValueType.Boolean,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property1\":true,\"Property2\":123}");
    }

    [Test]
    public async Task SetBooleanPropertyToNull()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property\":{}}";
        var options = new JsonTransformOptions
        {
            Path = "Property",
            Value = null,
            Type = JsonValueType.Boolean,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property\":null}");
    }

    [Test]
    public async Task SetNumberProperty()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property1\":\"Value\",\"Property2\":123}";
        var options = new JsonTransformOptions
        {
            Path = "Property2",
            Value = "69.420",
            Type = JsonValueType.Number,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property1\":\"Value\",\"Property2\":69.42}");
    }

    [Test]
    public async Task SetNumberPropertyToNull()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property\":{}}";
        var options = new JsonTransformOptions
        {
            Path = "Property",
            Value = null,
            Type = JsonValueType.Number,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property\":null}");
    }

    [Test]
    public async Task SetObjectProperty()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property1\":false,\"Property2\":null}";
        var options = new JsonTransformOptions
        {
            Path = "Property1",
            Value = "{\"ChildProperty\":\"ChildValue\"}",
            Type = JsonValueType.Object,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property1\":{\"ChildProperty\":\"ChildValue\"},\"Property2\":null}");
    }

    [Test]
    public async Task SetObjectPropertyToNull()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property\":{}}";
        var options = new JsonTransformOptions
        {
            Path = "Property",
            Value = null,
            Type = JsonValueType.Object,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property\":null}");
    }

    [Test]
    public async Task SetStringProperty()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property1\":\"Value\",\"Property2\":\"Value 2\"}";
        var options = new JsonTransformOptions
        {
            Path = "Property2",
            Value = "NewValue",
            Type = JsonValueType.String,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property1\":\"Value\",\"Property2\":\"NewValue\"}");
    }

    [Test]
    public async Task SetStringPropertyToNull()
    {
        var handler = new JsonTransformHandler();

        const string input = "{\"Property1\":\"Value\",\"Property2\":\"Value 2\"}";
        var options = new JsonTransformOptions
        {
            Path = "Property1",
            Value = null,
            Type = JsonValueType.String,
            Indented = false,
        };
        var result = await handler.ExecuteAsync(input, options);

        await Assert.That(result).IsEqualTo("{\"Property1\":null,\"Property2\":\"Value 2\"}");
    }
}
