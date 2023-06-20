using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Credible.Shared;

public class DefaultValueDictionary<TKey, TValue> : IDictionary<TKey, TValue?>
    where TKey : notnull
{
    private readonly Dictionary<TKey, TValue?> _dictionary = new();

    public DefaultValueDictionary()
    {
    }

    public DefaultValueDictionary(IDictionary<TKey, TValue>? source)
    {
        if (source != null)
        {
            foreach (var item in source)
            {
                _dictionary.Add(item.Key, item.Value);
            }
        }
    }

    public int Count => _dictionary.Count;
    public bool IsReadOnly => false;
    public ICollection<TKey> Keys => _dictionary.Keys;
    public ICollection<TValue?> Values => _dictionary.Values;

    public TValue? this[TKey key]
    {
        get => _dictionary.TryGetValue(key, out var value) ? value : default;
        set => _dictionary[key] = value;
    }

    public void Add(TKey key, TValue? value)
    {
        _dictionary.Add(key, value);
    }

    public void Add(KeyValuePair<TKey, TValue?> item)
    {
        Add(item.Key, item.Value);
    }

    public void Clear()
    {
        _dictionary.Clear();
    }

    public bool Contains(KeyValuePair<TKey, TValue?> item)
    {
        return _dictionary.Contains(item);
    }

    public bool ContainsKey(TKey key)
    {
        return _dictionary.ContainsKey(key);
    }

    public void CopyTo(KeyValuePair<TKey, TValue?>[] array, int arrayIndex)
    {
        ((IDictionary<TKey, TValue?>)_dictionary).CopyTo(array, arrayIndex);
    }

    public IEnumerator<KeyValuePair<TKey, TValue?>> GetEnumerator()
    {
        return _dictionary.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public bool Remove(TKey key)
    {
        return _dictionary.Remove(key);
    }

    public bool Remove(KeyValuePair<TKey, TValue?> item)
    {
        return _dictionary.Remove(item.Key);
    }

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue? value)
    {
        return _dictionary.TryGetValue(key, out value);
    }
}
