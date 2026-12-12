using ArchTwin.Core;

namespace ArchTwin.Vision;

public sealed record VisualCritique(
    double MaterialScore,
    double SilhouetteScore,
    double FacadeRhythmScore,
    double CompositeScore,
    string Viewpoint,
    double Confidence,
    string LowerMat,
    string UpperMat,
    string RoofMat,
    string? DomeMat,
    string? RoofForm,
    string DaymarkPattern,
    IReadOnlyDictionary<string, string> AlbedoTints,
    string Critique);

public static class VisualCriticPatcher
{
    public static bool TryParseCritique(string rawJson, out VisualCritique? critique, out string error)
    {
        critique = null;
        error = "not_implemented";
        return false;
    }

    public static MassingFootprintInput ApplyPatch(MassingFootprintInput footprint, VisualCritique critique, double minConfidence = 0.75) =>
        footprint;

    public static bool ShouldAcceptRevision(double beforeComposite, double afterComposite, bool isWatertight, double minGain = 0.25) =>
        false;
}
