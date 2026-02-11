using System.Net;
using System.Text.Json;
using WebOptimizationApp.Caching;
using WebOptimizationApp.Models;

namespace WebOptimizationApp.Services;

public sealed class FrankfurterApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly IResponseCache? _cache;
    private readonly TimeSpan _defaultCacheTtl;

    public FrankfurterApiClient(HttpClient httpClient, IResponseCache? cache = null, TimeSpan? defaultCacheTtl = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _cache = cache;
        _defaultCacheTtl = defaultCacheTtl ?? TimeSpan.FromMinutes(5);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetCurrenciesAsync(
        bool useCache = true,
        CancellationToken cancellationToken = default)
    {
        var endpoint = "currencies";
        return await GetAndParseAsync(endpoint, ParseCurrencies, useCache, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RatesApiResponse> GetLatestRatesAsync(
        string baseCurrency,
        IEnumerable<string>? targetSymbols = null,
        bool useCache = true,
        CancellationToken cancellationToken = default)
    {
        var endpoint = BuildLatestEndpoint(baseCurrency, targetSymbols);
        return await GetAndParseAsync(endpoint, ParseRates, useCache, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RatesApiResponse> GetRatesByDateAsync(
        DateOnly date,
        string baseCurrency,
        IEnumerable<string>? targetSymbols = null,
        bool useCache = true,
        CancellationToken cancellationToken = default)
    {
        var endpoint = BuildHistoricalEndpoint(date, baseCurrency, targetSymbols);
        return await GetAndParseAsync(endpoint, ParseRates, useCache, cancellationToken).ConfigureAwait(false);
    }

    private async Task<T> GetAndParseAsync<T>(
        string endpoint,
        Func<string, T> parse,
        bool useCache,
        CancellationToken cancellationToken)
    {
        if (useCache && _cache is not null && _cache.TryGetValue(endpoint, out T? cachedValue) && cachedValue is not null)
        {
            return cachedValue;
        }

        try
        {
            using var response = await _httpClient.GetAsync(endpoint, cancellationToken).ConfigureAwait(false);
            var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                throw new ApiClientException(
                    $"API returned non-success status code {(int)response.StatusCode} for '{endpoint}'.",
                    response.StatusCode,
                    content);
            }

            T parsed;
            try
            {
                parsed = parse(content);
            }
            catch (JsonException ex)
            {
                throw new ApiClientException($"Invalid JSON format for '{endpoint}'.", null, content, ex);
            }

            if (useCache && _cache is not null)
            {
                _cache.Set(endpoint, parsed, _defaultCacheTtl);
            }

            return parsed;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Request timeout for '{endpoint}'.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiClientException($"HTTP request error for '{endpoint}'.", null, null, ex);
        }
    }

    private static IReadOnlyDictionary<string, string> ParseCurrencies(string json)
    {
        var result = JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions);
        if (result is null || result.Count == 0)
        {
            throw new JsonException("Currency list is empty.");
        }

        return result;
    }

    private static RatesApiResponse ParseRates(string json)
    {
        var result = JsonSerializer.Deserialize<RatesApiResponse>(json, JsonOptions);
        if (result is null || string.IsNullOrWhiteSpace(result.BaseCurrency))
        {
            throw new JsonException("Rates payload is empty.");
        }

        return result;
    }

    private static string BuildLatestEndpoint(string baseCurrency, IEnumerable<string>? targetSymbols)
    {
        return BuildEndpoint("latest", baseCurrency, targetSymbols);
    }

    private static string BuildHistoricalEndpoint(DateOnly date, string baseCurrency, IEnumerable<string>? targetSymbols)
    {
        return BuildEndpoint(date.ToString("yyyy-MM-dd"), baseCurrency, targetSymbols);
    }

    private static string BuildEndpoint(string path, string baseCurrency, IEnumerable<string>? targetSymbols)
    {
        var normalizedBase = NormalizeCurrency(baseCurrency, nameof(baseCurrency));
        var normalizedSymbols = NormalizeCurrencies(targetSymbols);

        var endpoint = $"{path}?from={normalizedBase}";
        if (normalizedSymbols.Count > 0)
        {
            endpoint = $"{endpoint}&to={string.Join(',', normalizedSymbols)}";
        }

        return endpoint;
    }

    private static string NormalizeCurrency(string currency, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            throw new ArgumentException("Currency cannot be empty.", parameterName);
        }

        return currency.Trim().ToUpperInvariant();
    }

    private static IReadOnlyList<string> NormalizeCurrencies(IEnumerable<string>? symbols)
    {
        if (symbols is null)
        {
            return [];
        }

        return symbols
            .Where(static item => !string.IsNullOrWhiteSpace(item))
            .Select(static item => item.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}