using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ArchTwin.Vision;

public sealed record DriftSample(string ItemId, string Title, double DriftScore, bool AlreadyVlmVerified);

public sealed record SmedBatchPlan(bool ShouldShiftNow, int CandidateCount, double EstimatedTotalSeconds, double AmortizedSecPerImage, string Reason);

public static class CatalogDriftRanker
{
    public static double ComputeDrift(float[] embA, float[] embB)
    {
        ArgumentNullException.ThrowIfNull(embA);
        ArgumentNullException.ThrowIfNull(embB);

        if (embA.Length == 0 || embA.Length != embB.Length)
            throw new ArgumentException("Embedding arrays must have equal non-zero lengths.", nameof(embA));

        double dot = 0.0, normA = 0.0, normB = 0.0;
        for (int i = 0; i < embA.Length; i++)
        {
            float a = embA[i];
            float b = embB[i];
            dot += a * b;
            normA += a * a;
            normB += b * b;
        }

        if (normA <= 1e-12 || normB <= 1e-12)
            return 1.0;

        double cosSim = dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
        return Math.Round(Math.Clamp(1.0 - cosSim, 0.0, 2.0), 6);
    }

    public static IReadOnlyList<DriftSample> RankWorstUnverified(IEnumerable<DriftSample> samples, int topK)
    {
        ArgumentNullException.ThrowIfNull(samples);

        if (topK <= 0)
            return Array.Empty<DriftSample>();

        return samples
            .Where(s => !s.AlreadyVlmVerified)
            .OrderByDescending(s => s.DriftScore)
            .ThenBy(s => s.ItemId, StringComparer.OrdinalIgnoreCase)
            .Take(topK)
            .ToList();
    }

    public static async Task<IReadOnlyList<TOut>> RunBoundedAsync<TIn, TOut>(
        IReadOnlyList<TIn> items,
        int maxConcurrency,
        Func<TIn, CancellationToken, Task<TOut>> work,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(work);

        int n = items.Count;
        if (n == 0)
            return Array.Empty<TOut>();

        int concurrency = Math.Max(1, maxConcurrency);
        TOut[] results = new TOut[n];

        using var semaphore = new SemaphoreSlim(concurrency, concurrency);
        var tasks = new Task[n];

        for (int i = 0; i < n; i++)
        {
            int index = i;
            tasks[i] = Task.Run(async () =>
            {
                await semaphore.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    results[index] = await work(items[index], ct).ConfigureAwait(false);
                }
                finally
                {
                    semaphore.Release();
                }
            }, ct);
        }

        await Task.WhenAll(tasks).ConfigureAwait(false);
        return results;
    }

    public static SmedBatchPlan EvaluateSmedBatch(int candidateCount, double secPerImageAtC2 = 2.4, double smedRoundTripSec = 200.0)
    {
        int n = Math.Max(0, candidateCount);
        double estTotal = n == 0 ? 0.0 : smedRoundTripSec + n * secPerImageAtC2;
        double amortized = n == 0 ? smedRoundTripSec : estTotal / n;
        bool shouldShift = n >= 10 || (n > 0 && amortized <= secPerImageAtC2 * 4.5);

        string reason = n == 0
            ? "No candidates; SMED round-trip not needed."
            : (shouldShift
                ? $"Shift recommended: n={n}, estTotal={estTotal:F1}s, amortized={amortized:F1}s/img."
                : $"No shift: n={n}, estTotal={estTotal:F1}s, amortized={amortized:F1}s/img (SMED overhead dominates).");

        return new SmedBatchPlan(shouldShift, n, estTotal, amortized, reason);
    }
}
