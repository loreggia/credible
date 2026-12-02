using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Credible.Server.Infrastructure.Transport;
using Credible.Shared.Transport;

namespace Credible.Server.Infrastructure;

/// <summary>
/// The JSON settings of the API: a <c>null</c> where the request DTO's nullable annotations don't allow one, as a
/// property value or as an item of a list, fails the deserialization, so it's refused with a 400 before a handler sees
/// it. The sensitive values (<see cref="SensitiveAttribute"/>) are sealed with a transport session
/// (<see cref="SensitiveValueConverter"/>).
/// </summary>
public static class RequestJson
{
    /// <summary>
    /// Respects the nullable annotations when deserializing with <paramref name="options"/>.
    /// </summary>
    /// <param name="options">The options to change; they must not be in use yet.</param>
    public static void Configure(JsonSerializerOptions options)
    {
        // Not RespectRequiredConstructorParameters: that would also make the nullable parameters without a default
        // value required, e.g. a description left out of the body. Missing non-nullable values are refused by
        // MVC's implicit [Required] validation instead.
        options.RespectNullableAnnotations = true;
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver()).WithAddedModifier(
            Modify
        );
    }

    private static void Modify(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        var nullabilityContext = new NullabilityInfoContext();
        foreach (var property in typeInfo.Properties)
        {
            if (
                property.PropertyType == typeof(string)
                && property.AttributeProvider?.IsDefined(typeof(SensitiveAttribute), inherit: true) == true
            )
            {
                property.CustomConverter = SensitiveValueConverter.Instance;
            }

            // only the requests are checked: a response with a null in a non-nullable property is still written
            if (!property.PropertyType.IsValueType)
            {
                property.IsGetNullable = true;
            }

            if (property.CustomConverter == null && HasNonNullableItems(property, nullabilityContext))
            {
                property.CustomConverter = (JsonConverter)
                    Activator.CreateInstance(typeof(NonNullItemsConverter<>).MakeGenericType(property.PropertyType))!;
            }
        }
    }

    /// <summary>
    /// Whether the property is a list (an array or a generic collection of one item type) whose items are a
    /// reference type that isn't annotated as nullable. The nullable annotations of type arguments are only known
    /// from the property, so <see cref="JsonSerializerOptions.RespectNullableAnnotations"/> doesn't check them.
    /// </summary>
    private static bool HasNonNullableItems(JsonPropertyInfo property, NullabilityInfoContext nullabilityContext)
    {
        var type = property.PropertyType;
        if (type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type))
        {
            return false;
        }

        NullabilityInfo info;
        switch (property.AttributeProvider)
        {
            case PropertyInfo propertyInfo:
                info = nullabilityContext.Create(propertyInfo);
                break;
            case FieldInfo fieldInfo:
                info = nullabilityContext.Create(fieldInfo);
                break;
            default:
                return false;
        }

        NullabilityInfo? item;
        if (type.IsArray)
        {
            item = info.ElementType;
        }
        else if (
            type.IsGenericType
            && info.GenericTypeArguments.Length == 1
            && typeof(IEnumerable<>).MakeGenericType(type.GetGenericArguments()[0]).IsAssignableFrom(type)
        )
        {
            item = info.GenericTypeArguments[0];
        }
        else
        {
            return false;
        }

        return item is { ReadState: NullabilityState.NotNull, Type.IsValueType: false };
    }

    private sealed class NonNullItemsConverter<T> : JsonConverter<T>
        where T : IEnumerable
    {
        public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            T? value;
            try
            {
                // the type's own converter: this one is only set on the properties
                value = JsonSerializer.Deserialize<T>(ref reader, options);
            }
            catch (JsonException ex) when (ex.Path != null)
            {
                // the path is relative to the list here; the outer deserialization adds the list's path
                throw new NestedJsonException(ex);
            }
            if (value != null && value.Cast<object?>().Any(item => item == null))
            {
                throw new NullItemJsonException();
            }
            return value;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value, options);
    }
}

/// <summary>
/// A list in a request has a <c>null</c> item where its type doesn't allow one.
/// </summary>
public sealed class NullItemJsonException() : JsonException("The list can't contain null items.");

/// <summary>
/// A deserialization failed inside a list checked for null items: its <see cref="JsonException.Path"/> is the
/// list's, the inner exception's path is relative to the list.
/// </summary>
public sealed class NestedJsonException(JsonException inner) : JsonException(inner.Message, inner)
{
    /// <summary>
    /// The full path and the exception where the deserialization failed.
    /// </summary>
    public static (string? Path, JsonException Exception) Resolve(JsonException exception)
    {
        if (exception is not NestedJsonException { InnerException: JsonException inner })
        {
            return (exception.Path, exception);
        }

        var (innerPath, root) = Resolve(inner);
        return (exception.Path + innerPath?.TrimStart('$'), root);
    }
}
