using WebOptimizationApp.Models;

namespace WebOptimizationApp.Services;

public sealed class CurrencyRatesService
{
    private readonly FrankfurterApiClient _apiClient;

    public CurrencyRatesService(FrankfurterApiClient apiClient)
    {
        _apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
    }

    public async Task<IReadOnlyDictionary<string, RatesApiResponse>> GetLatestForBasesSequentialAsync(
        IEnumerable<string> baseCurrencies,
        IEnumerable<string>? targetSymbols,
        bool useCache,
        CancellationToken cancellationToken = default)
    {
        var normalizedBases = NormalizeBaseCurrencies(baseCurrencies);
        var result = new Dictionary<string, RatesApiResponse>(StringComparer.OrdinalIgnoreCase);

        foreach (var baseCurrency in normalizedBases)
        {
            var rates = await _apiClient
                .GetLatestRatesAsync(baseCurrency, targetSymbols, useCache, cancellationToken)
                .ConfigureAwait(false);

            result[baseCurrency] = rates;
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<string, RatesApiResponse>> GetLatestForBasesParallelAsync(
        IEnumerable<string> baseCurrencies,
        IEnumerable<string>? targetSymbols,
        bool useCache,
        CancellationToken cancellationToken = default)
    {
        var normalizedBases = NormalizeBaseCurrencies(baseCurrencies);

        var tasks = normalizedBases.Select(async baseCurrency =>
        {
            var rates = await _apiClient
                .GetLatestRatesAsync(baseCurrency, targetSymbols, useCache, cancellationToken)
                .ConfigureAwait(false);

            return new KeyValuePair<string, RatesApiResponse>(baseCurrency, rates);
        });

        var pairs = await Task.WhenAll(tasks).ConfigureAwait(false);
        return pairs.ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<string> NormalizeBaseCurrencies(IEnumerable<string> baseCurrencies)
    {
        if (baseCurrencies is null)
        {
            throw new ArgumentNullException(nameof(baseCurrencies));
        }

        var normalized = baseCurrencies
            .Where(static item => !string.IsNullOrWhiteSpace(item))
            .Select(static item => item.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (normalized.Count == 0)
        {
            throw new ArgumentException("At least one base currency is required.", nameof(baseCurrencies));
        }

        return normalized;
    }
}