using System.Diagnostics;
using System.Net;
using WebOptimizationApp.Caching;
using WebOptimizationApp.Services;

namespace WebOptimizationApp.Tests;

public sealed class FrankfurterApiClientTests
{
    [Fact]
    public async Task GetLatestRatesAsync_ParsesResponse()
    {
        const string payload = """
            {
                "amount": 1.0,
                "base": "USD",
                "date": "2026-02-10",
                "rates": {
                    "EUR": 0.952,
                    "JPY": 163.71
                }
            }
            """;

        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(FakeHttpMessageHandler.CreateJsonResponse(HttpStatusCode.OK, payload)));

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.test/")
        };

        var client = new FrankfurterApiClient(httpClient);

        var response = await client.GetLatestRatesAsync("usd", ["eur", "jpy"]);

        Assert.Equal("USD", response.BaseCurrency);
        Assert.Equal(new DateOnly(2026, 2, 10), response.Date);
        Assert.Equal(0.952m, response.Rates["EUR"]);
        Assert.Equal(163.71m, response.Rates["JPY"]);
    }

    [Fact]
    public async Task GetLatestRatesAsync_UsesCache_WhenEnabled()
    {
        const string payload = """
            {
                "amount": 1.0,
                "base": "USD",
                "date": "2026-02-10",
                "rates": { "EUR": 0.952 }
            }
            """;

        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(FakeHttpMessageHandler.CreateJsonResponse(HttpStatusCode.OK, payload)));

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.test/")
        };

        var cache = new InMemoryResponseCache();
        var client = new FrankfurterApiClient(httpClient, cache, TimeSpan.FromMinutes(10));

        _ = await client.GetLatestRatesAsync("USD", ["EUR"], useCache: true);
        _ = await client.GetLatestRatesAsync("USD", ["EUR"], useCache: true);

        Assert.Equal(1, handler.RequestCount);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public async Task GetLatestRatesAsync_ThrowsApiClientException_ForNonSuccessStatus()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(FakeHttpMessageHandler.CreateJsonResponse(HttpStatusCode.InternalServerError, "{\"error\":\"boom\"}")));

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.test/")
        };

        var client = new FrankfurterApiClient(httpClient);

        var exception = await Assert.ThrowsAsync<ApiClientException>(() =>
            client.GetLatestRatesAsync("USD", ["EUR"]));

        Assert.Equal(HttpStatusCode.InternalServerError, exception.StatusCode);
        Assert.Contains("non-success", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetLatestRatesAsync_ThrowsTimeoutException_WhenHandlerCancels()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            throw new TaskCanceledException("Simulated timeout"));

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.test/")
        };

        var client = new FrankfurterApiClient(httpClient);

        await Assert.ThrowsAsync<TimeoutException>(() =>
            client.GetLatestRatesAsync("USD", ["EUR"]));
    }

    [Fact]
    public async Task ParallelMode_IsFasterThan_SequentialMode()
    {
        const string payloadTemplate = """
            {
                "amount": 1.0,
                "base": "__BASE__",
                "date": "2026-02-10",
                "rates": { "EUR": 0.95 }
            }
            """;

        var handler = new FakeHttpMessageHandler(async (request, _) =>
        {
            await Task.Delay(180).ConfigureAwait(false);
            var query = request.RequestUri?.Query ?? string.Empty;
            var baseCurrency = ExtractQueryValue(query, "from") ?? "USD";
            var payload = payloadTemplate.Replace("__BASE__", baseCurrency, StringComparison.Ordinal);
            return FakeHttpMessageHandler.CreateJsonResponse(HttpStatusCode.OK, payload);
        });

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.test/")
        };

        var client = new FrankfurterApiClient(httpClient);
        var service = new CurrencyRatesService(client);
        var baseCurrencies = new[] { "USD", "EUR", "GBP", "JPY" };

        var sequentialWatch = Stopwatch.StartNew();
        _ = await service.GetLatestForBasesSequentialAsync(baseCurrencies, ["EUR"], useCache: false);
        sequentialWatch.Stop();

        var parallelWatch = Stopwatch.StartNew();
        _ = await service.GetLatestForBasesParallelAsync(baseCurrencies, ["EUR"], useCache: false);
        parallelWatch.Stop();

        Assert.True(parallelWatch.Elapsed < sequentialWatch.Elapsed, $"Parallel: {parallelWatch.Elapsed}; Sequential: {sequentialWatch.Elapsed}");
    }

    private static string? ExtractQueryValue(string query, string key)
    {
        var withoutQuestion = query.TrimStart('?');
        if (string.IsNullOrWhiteSpace(withoutQuestion))
        {
            return null;
        }

        foreach (var pair in withoutQuestion.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length != 2)
            {
                continue;
            }

            if (parts[0].Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(parts[1]);
            }
        }

        return null;
    }
}
