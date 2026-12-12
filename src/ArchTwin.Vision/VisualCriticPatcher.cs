using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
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
    private static readonly HashSet<string> ValidRoofs = new(StringComparer.OrdinalIgnoreCase)
    {
        MaterialClass.Shingle, MaterialClass.Slate, MaterialClass.Metal,
        MaterialClass.CopperPatina, MaterialClass.Terracotta, MaterialClass.WroughtIron, MaterialClass.Timber,
    };

    private static readonly HashSet<string> ValidRoofForms = new(StringComparer.OrdinalIgnoreCase)
    {
        "gable", "hip", "gambrel", "mansard", "dome", "flat",
    };

    private static readonly HashSet<string> ValidDaymarks = new(StringComparer.OrdinalIgnoreCase)
    {
        "none", "horizontal_bands", "spiral_bands",
    };

    private static readonly Regex HexRegex = new(@"^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);
    private static readonly Regex ThinkRegex = new(@"<think>[\s\S]*?</think>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool TryParseCritique(string rawJson, out VisualCritique? critique, out string error)
    {
        critique = null;
        error = "";
        if (string.IsNullOrWhiteSpace(rawJson)) { error = "empty_input"; return false; }

        string s = ThinkRegex.Replace(rawJson.Trim(), "").Trim();
        int start = s.IndexOf('{'), end = s.LastIndexOf('}');
        if (start < 0 || end <= start) { error = "no_json_object"; return false; }
        s = s[start..(end + 1)];

        try
        {
            using var doc = JsonDocument.Parse(s);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "root_not_object"; return false; }

            if (!TryGetScore(root, "material_score", 0, 5, out double matScore, out error)) return false;
            if (!TryGetScore(root, "silhouette_score", 0, 5, out double silScore, out error)) return false;
            if (!TryGetScore(root, "facade_rhythm_score", 0, 5, out double facScore, out error)) return false;
            if (!TryGetScore(root, "confidence", 0, 1, out double conf, out error)) return false;

            string lower = GetStr(root, "lower_mat").ToLowerInvariant();
            string upper = GetStr(root, "upper_mat").ToLowerInvariant();
            string roof = GetStr(root, "roof_mat").ToLowerInvariant();
            string? dome = GetOptStr(root, "dome_mat")?.ToLowerInvariant();
            string? roofForm = GetOptStr(root, "roof_form")?.ToLowerInvariant();
            string daymark = (GetOptStr(root, "daymark_pattern") ?? "none").ToLowerInvariant();
            string viewpoint = GetOptStr(root, "viewpoint") ?? "iso";
            string notes = GetStr(root, "critique");

            if (string.IsNullOrWhiteSpace(lower) || !MaterialPalette.All.ContainsKey(lower) || lower == MaterialClass.Glass)
            { error = $"invalid_lower_mat:{lower}"; return false; }
            if (string.IsNullOrWhiteSpace(upper) || !MaterialPalette.All.ContainsKey(upper) || upper == MaterialClass.Glass)
            { error = $"invalid_upper_mat:{upper}"; return false; }
            if (string.IsNullOrWhiteSpace(roof) || !ValidRoofs.Contains(roof))
            { error = $"invalid_roof_mat:{roof}"; return false; }
            if (dome is not null && !MaterialPalette.All.ContainsKey(dome))
            { error = $"invalid_dome_mat:{dome}"; return false; }
            if (roofForm is not null && !ValidRoofForms.Contains(roofForm))
            { error = $"invalid_roof_form:{roofForm}"; return false; }
            if (!ValidDaymarks.Contains(daymark))
            { error = $"invalid_daymark_pattern:{daymark}"; return false; }
            if (string.IsNullOrWhiteSpace(notes))
            { error = "missing_critique"; return false; }

            var tints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("albedo_tints", out var tEl) && tEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in tEl.EnumerateObject())
                {
                    string hex = prop.Value.ValueKind == JsonValueKind.String ? (prop.Value.GetString() ?? "").Trim() : "";
                    if (!HexRegex.IsMatch(hex)) { error = $"invalid_hex:{prop.Name}={hex}"; return false; }
                    tints[prop.Name] = hex.ToUpperInvariant();
                }
            }

            double comp = Math.Round(0.40 * matScore + 0.40 * silScore + 0.20 * facScore, 4);
            critique = new VisualCritique(matScore, silScore, facScore, comp, viewpoint, conf, lower, upper, roof, dome, roofForm, daymark, tints, notes);
            return true;
        }
        catch (Exception ex)
        {
            error = $"json_error:{ex.Message}";
            return false;
        }
    }

    public static MassingFootprintInput ApplyPatch(MassingFootprintInput footprint, VisualCritique critique, double minConfidence = 0.75)
    {
        ArgumentNullException.ThrowIfNull(footprint);
        ArgumentNullException.ThrowIfNull(critique);
        if (critique.Confidence < minConfidence) return footprint;

        string roofForm = footprint.RoofForm;
        var ext = footprint.Extravagant;
        if (!string.IsNullOrWhiteSpace(critique.RoofForm))
        {
            if (critique.RoofForm is "gable" or "hip" or "gambrel") roofForm = critique.RoofForm;
            else if (critique.RoofForm == "mansard")
            {
                roofForm = "hip";
                if (ext is not null) ext = ext with { IsMansardRoof = true };
            }
        }

        var wing = footprint.SecondaryWing is not null ? footprint.SecondaryWing with { WallMaterial = critique.LowerMat } : null;
        if (ext is not null)
        {
            string domeMat = !string.IsNullOrWhiteSpace(critique.DomeMat)
                ? critique.DomeMat
                : (ext.HasDome || ext.HasOnionDome ? critique.RoofMat : ext.DomeMaterial);
            var wing2 = ext.SecondWing is not null ? ext.SecondWing with { WallMaterial = critique.LowerMat } : null;
            ext = ext with { DomeMaterial = domeMat, SecondWing = wing2 };
        }

        var tags = footprint.Provenance.EvidenceTags
            .Concat([
                $"critic_score:{critique.CompositeScore.ToString("F2", CultureInfo.InvariantCulture)}",
                $"critic_view:{critique.Viewpoint}",
                $"critic_daymark:{critique.DaymarkPattern}",
            ])
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return footprint with
        {
            LowerWallMaterial = critique.LowerMat,
            UpperWallMaterial = critique.UpperMat,
            RoofMaterial = critique.RoofMat,
            RoofForm = roofForm,
            SecondaryWing = wing,
            Extravagant = ext,
            Provenance = footprint.Provenance with { EvidenceTags = tags },
        };
    }

    public static bool ShouldAcceptRevision(double beforeComposite, double afterComposite, bool isWatertight, double minGain = 0.25) =>
        isWatertight && double.IsFinite(beforeComposite) && double.IsFinite(afterComposite) && (afterComposite - beforeComposite) >= minGain;

    private static bool TryGetScore(JsonElement root, string name, double min, double max, out double value, out string error)
    {
        value = 0;
        if (!root.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Number)
        { error = $"missing_number:{name}"; return false; }
        value = el.GetDouble();
        if (!double.IsFinite(value) || value < min || value > max)
        { error = $"out_of_range:{name}={value}"; return false; }
        error = "";
        return true;
    }

    private static string GetStr(JsonElement root, string name) =>
        root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? (el.GetString() ?? "").Trim() : "";

    private static string? GetOptStr(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var el) || el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (el.ValueKind != JsonValueKind.String) return null;
        string s = (el.GetString() ?? "").Trim();
        return string.IsNullOrEmpty(s) ? null : s;
    }
}
