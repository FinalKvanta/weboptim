using WebOptimizationApp.Benchmark;
using WebOptimizationApp.Caching;
using WebOptimizationApp.Services;

using var httpClient = new HttpClient
{
    BaseAddress = new Uri("https://api.frankfurter.app/"),
    Timeout = TimeSpan.FromSeconds(10)
};

var cache = new InMemoryResponseCache();
var apiClient = new FrankfurterApiClient(httpClient, cache, TimeSpan.FromMinutes(5));
var ratesService = new CurrencyRatesService(apiClient);
var benchmark = new PerformanceBenchmark(ratesService);

try
{
    Console.WriteLine("=== Web Optimization Demo (Frankfurter API) ===");
    Console.WriteLine();

    var currencies = await apiClient.GetCurrenciesAsync();
    Console.WriteLine("Sample currencies:");
    foreach (var currency in currencies.Take(8))
    {
        Console.WriteLine($"- {currency.Key}: {currency.Value}");
    }

    Console.WriteLine();
    var latestRates = await apiClient.GetLatestRatesAsync("USD", ["EUR", "GBP", "JPY"]);
    Console.WriteLine($"Latest rates for {latestRates.BaseCurrency} on {latestRates.Date:yyyy-MM-dd}:");
    foreach (var rate in latestRates.Rates)
    {
        Console.WriteLine($"- {rate.Key}: {rate.Value:F4}");
    }

    Console.WriteLine();
    var historicalDate = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddMonths(-1));
    var historicalRates = await apiClient.GetRatesByDateAsync(historicalDate, "USD", ["EUR", "GBP", "JPY"]);
    Console.WriteLine($"Historical rates for {historicalRates.BaseCurrency} on {historicalRates.Date:yyyy-MM-dd}:");
    foreach (var rate in historicalRates.Rates)
    {
        Console.WriteLine($"- {rate.Key}: {rate.Value:F4}");
    }

    Console.WriteLine();
    var baseCurrencies = new[] { "USD", "EUR", "GBP", "JPY", "AUD", "CHF" };
    var targetSymbols = new[] { "EUR", "GBP", "JPY", "USD" };
    var performance = await benchmark.RunAsync(baseCurrencies, targetSymbols);

    Console.WriteLine("Performance comparison:");
    Console.WriteLine($"- Baseline (sequential, no cache): {performance.BaselineSequentialNoCache.TotalMilliseconds:F0} ms");
    Console.WriteLine($"- Optimized first run (parallel, cache warm-up): {performance.OptimizedParallelFirstRun.TotalMilliseconds:F0} ms");
    Console.WriteLine($"- Optimized second run (parallel, cache hit): {performance.OptimizedParallelCachedRun.TotalMilliseconds:F0} ms");
    Console.WriteLine($"- Parallel speedup: {performance.ParallelImprovementPercent:F1}%");
    Console.WriteLine($"- Cache speedup (second run): {performance.CacheImprovementPercent:F1}%");
    Console.WriteLine($"- Cache entries: {cache.Count}");
}
catch (TimeoutException ex)
{
    Console.Error.WriteLine($"Timeout error: {ex.Message}");
}
catch (ApiClientException ex)
{
    Console.Error.WriteLine($"API error: {ex.Message}");
    if (ex.StatusCode is not null)
    {
        Console.Error.WriteLine($"HTTP status: {(int)ex.StatusCode}");
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Unexpected error: {ex.Message}");
}