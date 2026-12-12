namespace ArchTwin.Core;

public sealed record EnvelopeObservation(
    string Id,
    string Kind,
    string View,
    double ValueMeters,
    double Weight = 1.0,
    string SourceRef = "");

public sealed record ReconciliationEntry(
    string Constraint,
    double ObservedA,
    double ObservedB,
    double ResolvedMeters,
    double DeltaMeters,
    string Note);

public sealed record SolvedEnvelope(
    string BuildingId,
    string Status,
    double WidthM,
    double DepthM,
    double EaveHeightM,
    double RidgeHeightM,
    double RoofPitchDeg,
    string RoofForm,
    double MaxReconciliationMm,
    IReadOnlyList<ReconciliationEntry> Reconciliations,
    IReadOnlyList<EnvelopeObservation> ImmutableObservations,
    string Reason);

/// <summary>
/// Game-agnostic Relational Envelope constraint solver (ported cleanly from upstream HABS solver @ bfda3b5
/// with all game-only angle snapping removed). Reconciles multi-sheet plan/elevation/section observations,
/// filters noisy Hough slope outliers, and preserves true metric pitch and millimeter reconciliation delta.
/// </summary>
public static class RelationalEnvelopeSolver
{
    public static SolvedEnvelope Solve(
        string buildingId,
        IReadOnlyList<EnvelopeObservation> observations,
        double maxReconciliationMeters = 0.025)
    {
        ArgumentNullException.ThrowIfNull(observations);
        var snapshot = observations.ToArray();
        var recs = new List<ReconciliationEntry>();

        var valid = snapshot
            .Where(o => double.IsFinite(o.ValueMeters) && o.ValueMeters > 0.0
                     && double.IsFinite(o.Weight) && o.Weight > 0.0)
            .ToArray();

        var widths = valid.Where(o => o.Kind == "plan_width").ToArray();
        var depths = valid.Where(o => o.Kind == "plan_depth").ToArray();
        var eaves = valid.Where(o => o.Kind == "eave_height").ToArray();
        var ridges = valid.Where(o => o.Kind == "ridge_height").ToArray();
        var rises = valid.Where(o => o.Kind == "section_rise").ToArray();
        var slopes = valid.Where(o => o.Kind == "roof_slope_deg" && o.ValueMeters < 89.5).ToArray();

        if (widths.Length == 0 || depths.Length == 0 || eaves.Length == 0
            || (ridges.Length == 0 && rises.Length == 0 && slopes.Length == 0))
        {
            return new SolvedEnvelope(
                buildingId, "HELD_INSUFFICIENT_CONSTRAINTS",
                0.0, 0.0, 0.0, 0.0, 0.0, "unknown", 0.0,
                Array.Empty<ReconciliationEntry>(), snapshot,
                "Missing required plan_width, plan_depth, eave_height, or vertical roof constraint.");
        }

        double maxLinearDeltaM = 0.0;
        double width = ResolveScalar("plan_width", widths, recs, ref maxLinearDeltaM);
        double depth = ResolveScalar("plan_depth", depths, recs, ref maxLinearDeltaM);
        double eave = ResolveScalar("eave_height", eaves, recs, ref maxLinearDeltaM);
        double? obsRidge = ridges.Length > 0 ? ResolveScalar("ridge_height", ridges, recs, ref maxLinearDeltaM) : null;
        double? obsRise = rises.Length > 0 ? ResolveScalar("section_rise", rises, recs, ref maxLinearDeltaM) : null;

        double halfSpan = Math.Min(width, depth) * 0.5;
        double resolvedRidge;
        double predictedPitchDeg;

        if (obsRise.HasValue && obsRidge.HasValue)
        {
            double predRidge = eave + obsRise.Value;
            double delta = Math.Abs(obsRidge.Value - predRidge);
            resolvedRidge = (obsRidge.Value + predRidge) * 0.5;
            maxLinearDeltaM = Math.Max(maxLinearDeltaM, delta);
            recs.Add(new ReconciliationEntry(
                "ridge_vs_eave_plus_rise", obsRidge.Value, predRidge, resolvedRidge, delta,
                "Bidirectional section_rise + eave_height vs observed ridge_height"));
            predictedPitchDeg = Math.Atan2(Math.Max(0.05, resolvedRidge - eave), halfSpan) * 180.0 / Math.PI;
        }
        else if (obsRise.HasValue)
        {
            resolvedRidge = eave + obsRise.Value;
            predictedPitchDeg = Math.Atan2(obsRise.Value, halfSpan) * 180.0 / Math.PI;
        }
        else if (obsRidge.HasValue)
        {
            resolvedRidge = obsRidge.Value;
            if (resolvedRidge <= eave + 0.05)
            {
                return new SolvedEnvelope(
                    buildingId, "HELD_CONFLICT_EXCEEDS_TOLERANCE",
                    width, depth, eave, resolvedRidge, 0.0, "unknown",
                    Math.Round(Math.Abs(eave - resolvedRidge) * 1000.0, 3),
                    recs, snapshot, "Observed ridge_height is not above eave_height.");
            }
            predictedPitchDeg = Math.Atan2(resolvedRidge - eave, halfSpan) * 180.0 / Math.PI;
        }
        else
        {
            predictedPitchDeg = WeightedMean(slopes);
            resolvedRidge = eave + halfSpan * Math.Tan(predictedPitchDeg * Math.PI / 180.0);
        }

        double finalRawPitchDeg = predictedPitchDeg;
        if (slopes.Length > 0)
        {
            var inliers = slopes.Where(o => Math.Abs(o.ValueMeters - predictedPitchDeg) <= 12.0).ToArray();
            int rejected = slopes.Length - inliers.Length;
            if (inliers.Length > 0)
                finalRawPitchDeg = WeightedMean(inliers);
            recs.Add(new ReconciliationEntry(
                "roof_slope_hough_filter", predictedPitchDeg, finalRawPitchDeg, finalRawPitchDeg, 0.0,
                $"Kept {inliers.Length}/{slopes.Length} slope observations (filtered {rejected} outside +/-12 deg)"));
        }

        double maxMm = Math.Round(maxLinearDeltaM * 1000.0, 3);
        if (maxLinearDeltaM > maxReconciliationMeters)
        {
            return new SolvedEnvelope(
                buildingId, "HELD_CONFLICT_EXCEEDS_TOLERANCE",
                Math.Round(width, 4), Math.Round(depth, 4), Math.Round(eave, 4),
                Math.Round(resolvedRidge, 4), Math.Round(finalRawPitchDeg, 2),
                "unknown", maxMm, recs, snapshot,
                $"Linear geometric conflict {maxMm:F1} mm exceeds tolerance {maxReconciliationMeters * 1000.0:F0} mm.");
        }

        return new SolvedEnvelope(
            buildingId, "SOLVED",
            Math.Round(width, 4), Math.Round(depth, 4), Math.Round(eave, 4),
            Math.Round(resolvedRidge, 4), Math.Round(finalRawPitchDeg, 2),
            "gable", maxMm, recs, snapshot,
            $"Solved within {maxMm:F1} mm max linear reconciliation.");
    }

    private static double ResolveScalar(
        string kind,
        EnvelopeObservation[] obs,
        List<ReconciliationEntry> recs,
        ref double maxLinearDeltaM)
    {
        double mean = WeightedMean(obs);
        if (obs.Length >= 2)
        {
            double minV = obs.Min(o => o.ValueMeters);
            double maxV = obs.Max(o => o.ValueMeters);
            double spread = maxV - minV;
            maxLinearDeltaM = Math.Max(maxLinearDeltaM, spread);
            recs.Add(new ReconciliationEntry(
                kind, minV, maxV, mean, spread,
                $"Weighted compromise across {obs.Length} {kind} observations"));
        }
        return mean;
    }

    private static double WeightedMean(EnvelopeObservation[] obs)
    {
        double sw = 0.0, sv = 0.0;
        foreach (var o in obs) { sw += o.Weight; sv += o.ValueMeters * o.Weight; }
        return sw > 0.0 ? sv / sw : 0.0;
    }
}
