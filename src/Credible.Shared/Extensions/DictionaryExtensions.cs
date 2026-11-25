namespace Credible.Shared.Extensions;

public static class DictionaryExtensions
{
    public static TValue GetOrAdd<TKey, TValue>(
        this IDictionary<TKey, TValue> dictionary,
        TKey key,
        Func<TValue> factory
    )
    {
        if (dictionary.TryGetValue(key, out var value))
        {
            return value;
        }

        value = factory();
        dictionary.Add(key, value);
        return value;
    }

    public static async Task<TValue> GetOrAddAsync<TKey, TValue>(
        this IDictionary<TKey, TValue> dictionary,
        TKey key,
        Func<Task<TValue>> factory
    )
    {
        if (dictionary.TryGetValue(key, out var value))
        {
            return value;
        }

        value = await factory();
        dictionary.Add(key, value);
        return value;
    }
}
