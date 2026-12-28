using System.Globalization;
using System.Text.Json;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Extensions;
using Credible.Server.Resources;
using Credible.Shared.Models.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Credible.Server.Features.Audit;

/// <summary>
/// Turns the values an audit entry recorded into the fields the audit log shows, with readable names and values, and
/// the rows they refer to by name. A value the database model no longer knows, e.g. of a renamed column, is shown as it
/// was recorded.
/// </summary>
public static class AuditFields
{
    /// <summary>
    /// Gets the fields of an entry: the changed values of an update, else the row's values that aren't empty. The
    /// columns of a key are only listed if there are several, e.g. the user and the role of a user's role.
    /// </summary>
    internal static IReadOnlyList<AuditField> Get(AuditEntry entry, AuditNameResolver names)
    {
        var fields = new List<AuditField>();
        if (entry.KeyValues.Count > 1)
        {
            foreach (var (name, value) in entry.KeyValues)
            {
                Add(name, value, null, changed: false);
            }
        }

        foreach (var name in entry.NewValues.Keys.Union(entry.OldValues.Keys))
        {
            JsonElement? oldValue = entry.OldValues.TryGetValue(name, out var o) ? o : null;
            JsonElement? newValue = entry.NewValues.TryGetValue(name, out var n) ? n : null;
            if (entry.Type == AuditType.Update)
            {
                Add(name, newValue, oldValue, changed: true);
            }
            else
            {
                Add(name, newValue ?? oldValue, null, changed: false);
            }
        }

        return fields;

        void Add(string name, JsonElement? value, JsonElement? oldValue, bool changed)
        {
            var property = entry.EntityType?.FindProperty(name);
            if (property != null && AuditModel.IsHidden(property))
            {
                return;
            }

            var isRedacted =
                (property != null && AuditRedaction.IsRedacted(property)) || IsRedacted(value) || IsRedacted(oldValue);
            var text = Format(value);
            var oldText = Format(oldValue);
            if (text == null && oldText == null)
            {
                return;
            }

            fields.Add(
                new AuditField(
                    (property == null ? GetText(name) : GetLabel(property)) ?? name,
                    text,
                    oldText,
                    changed,
                    isRedacted ? AuditFieldFormat.Hidden
                        : IsDate(property) ? AuditFieldFormat.Date
                        : AuditFieldFormat.Text
                )
            );

            string? Format(JsonElement? element)
            {
                if (element is not { } json)
                {
                    return null;
                }

                if (isRedacted)
                {
                    return json.ValueKind == JsonValueKind.Null ? null : AuditRedaction.RedactedValue;
                }

                if (property == null)
                {
                    return FormatValue(json);
                }

                return AuditModel.GetReference(property) is { } target
                    ? FormatReference(entry, target, json, names)
                    : FormatValue(json, property, names);
            }
        }
    }

    /// <summary>
    /// Names a property by the text with its name as the key, or a foreign key by what it refers to, e.g. <c>Folder</c>.
    /// <c>null</c> if it has no name.
    /// </summary>
    /// <param name="property">The property.</param>
    internal static string? GetLabel(IReadOnlyProperty property) =>
        GetText(property.Name)
        ?? (AuditModel.GetReference(property) is { } target ? AuditEntities.GetName(target.GetTableName()) : null);

    private static string? GetText(string name) =>
        AuditFieldTexts.ResourceManager.GetString(name, CultureInfo.CurrentUICulture);

    private static bool IsRedacted(JsonElement? value) =>
        value is { ValueKind: JsonValueKind.String } text && text.GetString() == AuditRedaction.RedactedValue;

    private static Type? GetValueType(IReadOnlyProperty? property) =>
        property == null ? null : Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;

    private static bool IsDate(IReadOnlyProperty? property)
    {
        var type = GetValueType(property);
        return type == typeof(DateTime) || type == typeof(DateTimeOffset);
    }

    /// <summary>
    /// Names the row a foreign key refers to, or gives its key if it no longer exists. <c>null</c> if it's empty, or
    /// temporary and the row isn't known.
    /// </summary>
    private static string? FormatReference(
        AuditEntry entry,
        IReadOnlyEntityType target,
        JsonElement value,
        AuditNameResolver names
    )
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            return entry.Is<ISecretValueData>() && target.ClrType == typeof(EnvironmentEntity)
                ? AuditTexts.DefaultEnvironment
                : null;
        }

        var reference = AuditEntry.GetReference(target, value) ?? names.GetOwner(entry, target.ClrType);
        return reference is { } row ? names.GetName(row) ?? row.Key : null;
    }

    private static string? FormatValue(JsonElement value, IReadOnlyProperty property, AuditNameResolver names)
    {
        if (
            GetValueType(property) is { IsEnum: true } type
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out var number)
        )
        {
            return ((Enum)Enum.ToObject(type, number)).GetDisplayName();
        }

        if (AuditModel.IsGrantee(property) && value.TryGetGuidText(out var uid))
        {
            return names.GetGrantee(uid) ?? uid.ToString();
        }

        return AuditModel.IsJsonText(property) && ParseJson(value) is { } json ? FormatValue(json) : FormatValue(value);
    }

    private static string? FormatValue(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.True => AuditTexts.Yes,
            JsonValueKind.False => AuditTexts.No,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Array => Join(value.EnumerateArray().Select(FormatItem)),
            // e.g. a federated credential's claim conditions
            JsonValueKind.Object => Join(value.EnumerateObject().Select(p => $"{p.Name} = {FormatItem(p.Value)}")),
            _ => value.GetRawText(),
        };

    private static string FormatItem(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();

    private static string? Join(IEnumerable<string> items)
    {
        var text = string.Join(", ", items);
        return text.Length == 0 ? null : text;
    }

    private static JsonElement? ParseJson(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { } text || !IsJson(text))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<JsonElement>(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // not numbers or words, which are JSON too but mean text here
    private static bool IsJson(string text) => text.StartsWith('[') || text.StartsWith('{');

    private static bool TryGetGuidText(this JsonElement value, out Guid guid) =>
        Guid.TryParse(AuditEntry.AsString(value), out guid);
}
