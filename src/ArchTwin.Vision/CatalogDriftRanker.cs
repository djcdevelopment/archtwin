namespace ArchTwin.Vision;

public sealed record DriftSample(string ItemId, string Title, double DriftScore, bool AlreadyVlmVerified);

public sealed record SmedBatchPlan(bool ShouldShiftNow, int CandidateCount, double EstimatedTotalSeconds, double AmortizedSecPerImage, string Reason);

public static class CatalogDriftRanker
{
    public static double ComputeDrift(float[] embA, float[] embB) => 1.0;

    public static IReadOnlyList<DriftSample> RankWorstUnverified(IEnumerable<DriftSample> samples, int topK) => [];

    public static Task<IReadOnlyList<TOut>> RunBoundedAsync<TIn, TOut>(
        IReadOnlyList<TIn> items,
        int maxConcurrency,
        Func<TIn, CancellationToken, Task<TOut>> work,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<TOut>>([]);

    public static SmedBatchPlan EvaluateSmedBatch(int candidateCount, double secPerImageAtC2 = 2.4, double smedRoundTripSec = 200.0) =>
        new(false, candidateCount, 0.0, 0.0, "stub");
}
