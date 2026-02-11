namespace WebOptimizationApp.Caching;

public interface IResponseCache
{
    bool TryGetValue<T>(string key, out T? value);

    void Set<T>(string key, T value, TimeSpan ttl);

    int Count { get; }
}