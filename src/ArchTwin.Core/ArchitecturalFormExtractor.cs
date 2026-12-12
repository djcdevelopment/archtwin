using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArchTwin.Core;

public sealed record ArchitecturalFormSpec(
    string RoofForm,
    bool UseLogWalls,
    int DormerCount,
    WingInput? SecondaryWing,
    IReadOnlyList<string> GroundedFormEvidence,
    bool HasPortico = false);

/// <summary>
/// Game-agnostic architectural roof/wing/dormer/portico classifier (ported cleanly from upstream HABS solver @ bfda3b5).
/// </summary>
public static class ArchitecturalFormExtractor
{
    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    public static ArchitecturalFormSpec ExtractFromText(
        string metaText,
        string ocrText,
        double widthM,
        double depthM,
        double eaveM,
        string baseWallMaterial = MaterialClass.Timber,
        int massCount = 0)
    {
        var allText = string.Join(' ', new[] { metaText, ocrText }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var ev = new List<string>();
        var normMat = baseWallMaterial?.ToLowerInvariant() is MaterialClass.Stone or MaterialClass.Brick or MaterialClass.Concrete or MaterialClass.Log
            ? baseWallMaterial.ToLowerInvariant() : MaterialClass.Timber;

        var gambrel = widthM >= 10.0 && eaveM >= 4.0 && (
            Regex.IsMatch(allText, @"\b(gambrel|plank[\s-]truss|monitor\s+roof)\b", Opts) ||
            (Regex.IsMatch(allText, @"\bbarn\b", Opts) && Regex.IsMatch(allText, @"\b(grain\s+elevator|hayloft|truss)\b", Opts)));
        var hip = !gambrel && Regex.IsMatch(allText, @"\b(hipped|hip\s+roof|pyramidal\s+roof)\b", Opts);
        var roofForm = gambrel ? "gambrel" : hip ? "hip" : "gable";
        if (gambrel) ev.Add(Regex.IsMatch(metaText, @"\b(gambrel|plank[\s-]truss|monitor\s+roof)\b", Opts) ? "meta:roof-gambrel" : "ocr:roof-gambrel");
        else if (hip) ev.Add(Regex.IsMatch(metaText, @"\b(hipped|hip\s+roof|pyramidal\s+roof)\b", Opts) ? "meta:roof-hip" : "ocr:roof-hip");

        var useLogWalls = normMat is not (MaterialClass.Stone or MaterialClass.Brick or MaterialClass.Concrete) && (
            Regex.IsMatch(allText, @"\b(horizontal\s+logs?|logs?\s+(cabin|construction|house|walls?|structure))\b", Opts) ||
            (Regex.IsMatch(allText, @"\blogs?\b", Opts) && Regex.IsMatch(metaText, @"\bcabin\b", Opts)));
        if (useLogWalls) ev.Add(Regex.IsMatch(metaText, @"\blogs?\b", Opts) ? "meta:log-walls" : "ocr:log-walls");

        var porticoRe = @"\b(portico|jeffersonian|classical\s+porch|columned\s+porch|pilasters?|raised\s+cottage|pediment)\b";
        var hasPortico = !useLogWalls && !Regex.IsMatch(metaText, @"\bbarn\b", Opts) && Regex.IsMatch(allText, porticoRe, Opts);
        if (hasPortico) ev.Add(Regex.IsMatch(metaText, porticoRe, Opts) ? "meta:portico" : "ocr:portico");

        WingInput? wing = null;
        var eastCue = Regex.IsMatch(allText, @"\bchute\s+outside\s+(?:of\s+)?the\s+east\b", Opts) ||
            (Regex.IsMatch(allText, @"\bgrain\s+elevator\b", Opts) && Regex.IsMatch(allText, @"\beast\b", Opts));
        if (eastCue)
        {
            wing = new WingInput("east", Math.Clamp(widthM * 0.22, 4.0, 6.0), Math.Clamp(depthM * 0.55, 4.0, 5.0),
                ClampEave(eaveM, 4.0), MaterialClass.Timber, "shed");
            ev.Add("meta:wing-east-chute");
        }
        else
        {
            var metaCue = Regex.IsMatch(metaText, @"\b(addition|sleeping\s+porch(es)?|asymmetrical|wing)\b", Opts);
            var ocrCue = Regex.IsMatch(allText, @"\b(sleeping\s+porch(es)?|asymmetrical|wing|shed\s+addition|top\s+of\s+shed|stick[\s-]frame\s+addition|frame\s+addition)\b", Opts) ||
                (Regex.IsMatch(allText, @"\b(ell|shed)\b", Opts) && Regex.IsMatch(metaText, @"\b(house|farmhouse|cabin|cottage)\b", Opts));
            if (metaCue || ocrCue || massCount >= 3)
            {
                var mat = Regex.IsMatch(allText, @"\b(stick[\s-]frame|frame\s+addition)\b", Opts) ? MaterialClass.Timber : normMat;
                var roofMode = Regex.IsMatch(allText, @"\b(shed|sleeping\s+porch(es)?|addition)\b", Opts) ? "shed" : "gable";
                wing = new WingInput("north", Math.Clamp(Math.Round(widthM * 0.45), 4.0, 8.0),
                    Math.Clamp(Math.Round(Math.Max(depthM * 0.45, 4.0)), 4.0, 6.0), ClampEave(eaveM, 2.8), mat, roofMode);
                if (massCount >= 3) ev.Add($"graph:masses-{massCount}");
                ev.Add(metaCue ? "meta:wing-north" : "ocr:wing-north");
            }
        }

        var dormerCue = Regex.IsMatch(allText, @"\bdormers?\b", Opts);
        var houseCue = !useLogWalls && normMat != MaterialClass.Log && !Regex.IsMatch(metaText, @"\bbarn\b", Opts) &&
            Regex.IsMatch(metaText, @"\b(house|cottage|farmhouse)\b", Opts) && widthM >= 8.0;
        var dormerCount = (roofForm == "gable" && eaveM >= 3.5 && (dormerCue || houseCue)) ? (widthM >= 14.0 ? 3 : 2) : 0;
        if (dormerCount > 0) ev.Add(dormerCue ? "ocr:dormers" : "meta:dormers");

        return new ArchitecturalFormSpec(roofForm, useLogWalls, dormerCount, wing, ev.Distinct(StringComparer.Ordinal).ToList(), hasPortico);
    }

    public static ArchitecturalFormSpec Extract(
        string buildingId, string? sheetsDir, string? corpusDir, string? evidenceGraphPath,
        double widthM, double depthM, double eaveM, string baseWallMaterial = MaterialClass.Timber)
    {
        var metaText = ReadMeta(corpusDir);
        var ocrText = ReadOcr(sheetsDir);
        var massCount = ReadMassCount(evidenceGraphPath);
        return ExtractFromText(metaText, ocrText, widthM, depthM, eaveM, baseWallMaterial, massCount);
    }

    private static double ClampEave(double mainEave, double cap) =>
        Math.Clamp(Math.Min(mainEave, cap), 2.2, Math.Max(2.2, mainEave));

    private static string ReadMeta(string? corpusDir)
    {
        if (string.IsNullOrWhiteSpace(corpusDir)) return "";
        string p = Path.Combine(corpusDir, "metadata.json");
        try
        {
            if (!File.Exists(p)) return "";
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            var parts = new List<string>();
            foreach (var k in new[] { "title", "building_type", "notes", "description" })
            {
                if (!doc.RootElement.TryGetProperty(k, out var el)) continue;
                if (el.ValueKind == JsonValueKind.String) parts.Add(el.GetString() ?? "");
                else if (el.ValueKind == JsonValueKind.Array)
                    foreach (var item in el.EnumerateArray())
                        if (item.ValueKind == JsonValueKind.String) parts.Add(item.GetString() ?? "");
            }
            return string.Join(' ', parts.Where(s => !string.IsNullOrWhiteSpace(s)));
        }
        catch { return ""; }
    }

    private static string ReadOcr(string? sheetsDir)
    {
        if (string.IsNullOrWhiteSpace(sheetsDir) || !Directory.Exists(sheetsDir)) return "";
        var parts = new List<string>();
        try
        {
            foreach (var f in Directory.GetFiles(sheetsDir, "ocr.json", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(f));
                    foreach (var key in new[] { "tokens", "words" })
                    {
                        if (!doc.RootElement.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
                        foreach (var t in arr.EnumerateArray())
                            if (t.ValueKind == JsonValueKind.Object && t.TryGetProperty("text", out var txt) && txt.ValueKind == JsonValueKind.String)
                                parts.Add(txt.GetString() ?? "");
                    }
                }
                catch { }
            }
        }
        catch { }
        return string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    private static int ReadMassCount(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return 0;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.TryGetProperty("masses", out var m) && m.ValueKind == JsonValueKind.Array ? m.GetArrayLength() : 0;
        }
        catch { return 0; }
    }
}
