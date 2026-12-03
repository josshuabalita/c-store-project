using System.Diagnostics;

namespace ColumnStore.Bench;

public static class Timing
{
    public static (double FirstMs, double MedianMs) Measure(Action action, int runs)
    {
        var first = Time(action);
        var times = new double[runs];
        for (var i = 0; i < runs; i++)
        {
            times[i] = Time(action);
        }

        Array.Sort(times);
        return (first, runs == 0 ? first : Median(times));
    }

    private static double Time(Action action)
    {
        var watch = Stopwatch.StartNew();
        action();
        watch.Stop();
        return watch.Elapsed.TotalMilliseconds;
    }

    private static double Median(double[] sorted) =>
        sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[(sorted.Length / 2) - 1] + sorted[sorted.Length / 2]) / 2;
}
