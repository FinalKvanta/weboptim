namespace WebOptimizationApp.Benchmark;

public sealed record PerformanceComparisonResult(
    TimeSpan BaselineSequentialNoCache,
    TimeSpan OptimizedParallelFirstRun,
    TimeSpan OptimizedParallelCachedRun)
{
    public double ParallelImprovementPercent =>
        CalculateImprovement(BaselineSequentialNoCache, OptimizedParallelFirstRun);

    public double CacheImprovementPercent =>
        CalculateImprovement(OptimizedParallelFirstRun, OptimizedParallelCachedRun);

    private static double CalculateImprovement(TimeSpan before, TimeSpan after)
    {
        if (before <= TimeSpan.Zero)
        {
            return 0;
        }

        return (before.TotalMilliseconds - after.TotalMilliseconds) / before.TotalMilliseconds * 100.0;
    }
}