using System.Collections.Concurrent;

namespace WebOptimizationApp.Caching;

public sealed class InMemoryResponseCache : IResponseCache
{
    private sealed record CacheEntry(object Value, DateTimeOffset ExpiresAt);

    private readonly ConcurrentDictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);

    public int Count
    {
        get
        {
            RemoveExpiredEntries();
            return _entries.Count;
        }
    }

    public bool TryGetValue<T>(string key, out T? value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        if (!_entries.TryGetValue(key, out var entry))
        {
            return false;
        }

        if (entry.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            _entries.TryRemove(key, out _);
            return false;
        }

        if (entry.Value is not T typedValue)
        {
            return false;
        }

        value = typedValue;
        return true;
    }

    public void Set<T>(string key, T value, TimeSpan ttl)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Cache key cannot be empty.", nameof(key));
        }

        if (ttl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(ttl), "TTL should be greater than zero.");
        }

        _entries[key] = new CacheEntry(value!, DateTimeOffset.UtcNow.Add(ttl));
    }

    private void RemoveExpiredEntries()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in _entries)
        {
            if (entry.Value.ExpiresAt <= now)
            {
                _entries.TryRemove(entry.Key, out _);
            }
        }
    }
}