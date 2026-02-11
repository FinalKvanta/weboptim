using System.Diagnostics;
using WebOptimizationApp.Services;

namespace WebOptimizationApp.Benchmark;

public sealed class PerformanceBenchmark
{
    private readonly CurrencyRatesService _ratesService;

    public PerformanceBenchmark(CurrencyRatesService ratesService)
    {
        _ratesService = ratesService ?? throw new ArgumentNullException(nameof(ratesService));
    }

    public async Task<PerformanceComparisonResult> RunAsync(
        IEnumerable<string> baseCurrencies,
        IEnumerable<string> targetSymbols,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        await _ratesService
            .GetLatestForBasesSequentialAsync(baseCurrencies, targetSymbols, useCache: false, cancellationToken)
            .ConfigureAwait(false);
        var baseline = stopwatch.Elapsed;

        stopwatch.Restart();
        await _ratesService
            .GetLatestForBasesParallelAsync(baseCurrencies, targetSymbols, useCache: true, cancellationToken)
            .ConfigureAwait(false);
        var optimizedFirstRun = stopwatch.Elapsed;

        stopwatch.Restart();
        await _ratesService
            .GetLatestForBasesParallelAsync(baseCurrencies, targetSymbols, useCache: true, cancellationToken)
            .ConfigureAwait(false);
        var optimizedSecondRun = stopwatch.Elapsed;

        return new PerformanceComparisonResult(baseline, optimizedFirstRun, optimizedSecondRun);
    }
}