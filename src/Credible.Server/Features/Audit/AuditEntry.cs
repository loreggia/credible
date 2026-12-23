using System.Text.Json;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Audit;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Credible.Server.Features.Audit;

/// <summary>
/// An entry of the audit log, with its table, key and values looked up in the database model.
/// </summary>
internal sealed class AuditEntry
{
    public AuditEntry(AuditEntity row, AuditModel model)
    {
        Row = row;
        Type = Enum.TryParse<AuditType>(row.Type, out var type) ? type : AuditType.None;
        EntityType = model.Find(row.Table);
        KeyValues = Parse(row.PrimaryKey);
        OldValues = Parse(row.OldValues);
        NewValues = Parse(row.NewValues);
        Key = KeyValues.Count == 1 && AsString(KeyValues.Values.Single()) is { } key && !IsTemporary(key) ? key : null;
    }

    public AuditEntity Row { get; }

    public AuditType Type { get; }

    /// <summary>
    /// The changed entity, or <c>null</c> if its table no longer exists.
    /// </summary>
    public IEntityType? EntityType { get; }

    /// <summary>
    /// The row's key, or <c>null</c> if it has several columns or isn't known: the audit is written before the row is
    /// saved, so a created row has a temporary one there.
    /// </summary>
    public string? Key { get; set; }

    public IReadOnlyDictionary<string, JsonElement> KeyValues { get; }

    public IReadOnlyDictionary<string, JsonElement> OldValues { get; }

    public IReadOnlyDictionary<string, JsonElement> NewValues { get; }

    /// <summary>
    /// The changed row, if its key is known.
    /// </summary>
    public AuditReference? Reference =>
        EntityType != null && Key != null ? new AuditReference(EntityType.ClrType, Key) : null;

    public Guid? Uid => Guid.TryParse(GetString(nameof(IEntity.Uid)), out var uid) ? uid : null;

    public bool Is<TEntity>() => EntityType != null && EntityType.ClrType.IsAssignableTo(typeof(TEntity));

    /// <summary>
    /// Gets a recorded value: the one after the change, or before it for a deleted row.
    /// </summary>
    public string? GetString(string property) =>
        NewValues.TryGetValue(property, out var value) || OldValues.TryGetValue(property, out value)
            ? AsString(value)
            : null;

    /// <summary>
    /// Gets the row of <paramref name="entity"/> that the recorded values refer to.
    /// </summary>
    public AuditReference? GetReference(Type entity) =>
        References(NewValues)
            .Concat(References(OldValues))
            .Select(r => (AuditReference?)r)
            .FirstOrDefault(r => r!.Value.Entity == entity);

    /// <summary>
    /// Gets the rows that the recorded key and values, old and new, refer to.
    /// </summary>
    public IEnumerable<AuditReference> GetReferences() =>
        References(KeyValues).Concat(References(NewValues)).Concat(References(OldValues));

    /// <summary>
    /// Gets the row a foreign key refers to, or <c>null</c> if it's empty or temporary.
    /// </summary>
    public static AuditReference? GetReference(IReadOnlyEntityType target, JsonElement value) =>
        AsString(value) is { } key && !IsTemporary(key) ? new AuditReference(target.ClrType, key) : null;

    public static string? AsString(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };

    private IEnumerable<AuditReference> References(IReadOnlyDictionary<string, JsonElement> values)
    {
        foreach (var (name, value) in values)
        {
            if (
                EntityType?.FindProperty(name) is { } property
                && AuditModel.GetReference(property) is { } target
                && GetReference(target, value) is { } reference
            )
            {
                yield return reference;
            }
        }
    }

    // EF gives a row that isn't saved yet a negative key
    private static bool IsTemporary(string key) => long.TryParse(key, out var id) && id < 0;

    private static Dictionary<string, JsonElement> Parse(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
