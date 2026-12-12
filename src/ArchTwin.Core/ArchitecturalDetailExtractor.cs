using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArchTwin.Core;

public sealed record ArchitecturalDetailSpec(
    string LowerWallMaterial,
    string UpperWallMaterial,
    string RoofMaterial,
    bool HasFoundationPlinth,
    bool HasPorch,
    string? ChimneySide,
    int FrontWindowBays,
    IReadOnlyList<string> GroundedEvidence);

/// <summary>
/// Game-agnostic architectural material & opening extractor (ported cleanly from upstream HABS solver @ bfda3b5).
/// Maps HABS metadata + OCR directly to semantic architectural material classes (timber|log|stone|brick|concrete|shingle|slate|metal).
/// </summary>
public static class ArchitecturalDetailExtractor
{
    private static readonly RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex ConcreteRe = new(@"\bconcrete\b", Opts);
    private static readonly Regex BrickRe = new(@"\bbrick\b", Opts);
    private static readonly Regex StoneRe = new(@"\b(stone|sandstone|limestone|masonry)\b", Opts);
    private static readonly Regex MasonryAnyRe = new(@"\b(concrete|stone|sandstone|limestone|brick|masonry)\b", Opts);
    private static readonly Regex WoodSidingRe = new(@"\b(wood\s+siding|clapboard|wood\s+frame|siding)\b", Opts);
    private static readonly Regex StorySplitRe = new(@"\b((second|2nd|upper|first|1st|lower)\s+(floor|story|level)|up\s+to\s+the\s+second)\b", Opts);
    private static readonly Regex RaisedRe = new(@"\braised\s+(cottage|house|basement)\b", Opts);
    private static readonly Regex LogRe = new(@"\b(horizontal\s+log|log\s+cabin|log\s+construction|log\s+building)\b", Opts);
    private static readonly Regex OcrMasonryRe = new(@"\bwalls?\s*:[^.;\n]{0,35}\b(stone|sandstone|brick|concrete|masonry)\b", Opts);
    private static readonly Regex LoadBearingRe = new(@"\bload[\s-]*bearing[^.;\n]{0,25}\b(stone|sandstone|brick|masonry)\b", Opts);
    private static readonly Regex MasonryBldgRe = new(@"\b(stone|brick|masonry)\s+(cabin|house|barn|cottage|wall)\b", Opts);
    private static readonly Regex SlateRe = new(@"\bslate\b", Opts);
    private static readonly Regex MetalRoofRe = new(@"\b(standing\s+seam|corrugated\s+metal|sheet\s+metal)\b", Opts);
    private static readonly Regex ShingleRe = new(@"\b(shingles?|shakes?)\b|\bcedar\s+(shingles?|shakes?|roof)\b", Opts);
    private static readonly Regex PlinthRe = new(@"\b(foundation|basement|concrete|stone|piers?)\b|\braised\s+(cottage|house|basement|foundation)\b", Opts);
    private static readonly Regex PorchRe = new(@"\b(porch(es)?|verandah?s?|piazzas?|porticos?|stoops?)\b|\braised\s+cottage\b", Opts);
    private static readonly Regex ChimneyRe = new(@"\b(chimneys?|fireplaces?|hearths?)\b", Opts);
    private static readonly Regex WestRe = new(@"\bwest\b", Opts);
    private static readonly Regex StepsRe = new(@"\bsteps\b", Opts);
    private static readonly Regex CabinRe = new(@"\b(cabin|house|farmhouse|cottage)\b", Opts);

    public static ArchitecturalDetailSpec ExtractFromText(string metaText, string ocrText, double widthM, double depthM, double eaveM)
    {
        string all = metaText + "\n" + ocrText;
        var ev = new List<string>();
        string lower = MaterialClass.Timber, upper = MaterialClass.Timber;

        string ClassifyMasonry(string text) =>
            ConcreteRe.IsMatch(text) && !StoneRe.IsMatch(text) ? MaterialClass.Concrete
            : BrickRe.IsMatch(text) && !StoneRe.IsMatch(text) ? MaterialClass.Brick
            : MaterialClass.Stone;

        if ((MasonryAnyRe.IsMatch(metaText) || MasonryAnyRe.IsMatch(ocrText))
            && (WoodSidingRe.IsMatch(metaText) || WoodSidingRe.IsMatch(ocrText))
            && (StorySplitRe.IsMatch(metaText) || StorySplitRe.IsMatch(ocrText)))
        {
            lower = ClassifyMasonry(all);
            upper = MaterialClass.Timber;
            ev.Add((MasonryAnyRe.IsMatch(metaText) && WoodSidingRe.IsMatch(metaText) ? "meta:" : "ocr:") + "split-masonry-timber");
        }
        else if (RaisedRe.IsMatch(all) && eaveM >= 4.0)
        {
            lower = BrickRe.IsMatch(all) ? MaterialClass.Brick : MaterialClass.Stone;
            upper = MaterialClass.Timber;
            ev.Add((RaisedRe.IsMatch(metaText) ? "meta:" : "ocr:") + "raised-split");
        }
        else if ((MasonryAnyRe.IsMatch(metaText) && !LogRe.IsMatch(all))
            || OcrMasonryRe.IsMatch(ocrText) || LoadBearingRe.IsMatch(ocrText) || MasonryBldgRe.IsMatch(ocrText))
        {
            string m = ClassifyMasonry(all);
            lower = m; upper = m;
            ev.Add((MasonryAnyRe.IsMatch(metaText) ? "meta:" : "ocr:") + "masonry-walls");
        }

        string roof = MaterialClass.Shingle;
        if (SlateRe.IsMatch(all)) { roof = MaterialClass.Slate; ev.Add("roof-slate"); }
        else if (MetalRoofRe.IsMatch(all)) { roof = MaterialClass.Metal; ev.Add("roof-metal"); }
        else if (ShingleRe.IsMatch(all)) { roof = MaterialClass.Shingle; ev.Add("roof-shingle"); }

        bool plinth = (lower == MaterialClass.Timber || lower == MaterialClass.Log) && PlinthRe.IsMatch(all);
        if (plinth) ev.Add((PlinthRe.IsMatch(metaText) ? "meta:" : "ocr:") + "foundation-plinth");

        bool porch = PorchRe.IsMatch(all) || (StepsRe.IsMatch(all) && CabinRe.IsMatch(all));
        if (porch) ev.Add((PorchRe.IsMatch(metaText) || StepsRe.IsMatch(metaText) ? "meta:" : "ocr:") + "porch");

        string? chimney = null;
        var cm = ChimneyRe.Match(all);
        if (cm.Success)
        {
            int s = Math.Max(0, cm.Index - 40);
            int e = Math.Min(all.Length, cm.Index + cm.Length + 40);
            chimney = WestRe.IsMatch(all.Substring(s, e - s)) ? "west" : "east";
            ev.Add((ChimneyRe.IsMatch(metaText) ? "meta:chimney-" : "ocr:chimney-") + chimney);
        }

        double span = Math.Max(widthM, depthM);
        int bays = span < 6.0 ? 1 : span < 10.0 ? 2 : span < 15.0 ? 3 : span < 20.0 ? 4 : 5;
        return new ArchitecturalDetailSpec(lower, upper, roof, plinth, porch, chimney, bays, ev.Distinct().ToList());
    }

    public static ArchitecturalDetailSpec Extract(string buildingId, string? sheetsDir, string? corpusDir, double widthM, double depthM, double eaveM) =>
        ExtractFromText(LoadMeta(corpusDir), LoadOcr(sheetsDir), widthM, depthM, eaveM);

    public static IReadOnlyList<WallOpeningInput> BuildRhythmicOpenings(double widthM, double depthM, int frontWindowBays)
    {
        int bays = Math.Clamp(frontWindowBays, 1, 5);
        double w = Math.Max(0.0, widthM);
        var list = new List<WallOpeningInput>();
        if (w <= 0.0) return list;

        list.Add(new WallOpeningInput("door-south", "south", "door", w * 0.5, Math.Min(1.2, w * 0.25), 0.0, 2.15));
        if (w < 3.6) return list;

        double center = w * 0.5;
        double leftSpan = (center - 2.0) - 1.4;
        if (leftSpan >= 0.0)
        {
            int maxPairs = 1 + (int)Math.Floor(leftSpan / 2.6);
            int pairs = Math.Min(maxPairs, Math.Max(1, bays / 2));
            for (int i = 0; i < pairs; i++)
            {
                double uL = pairs == 1 ? 1.4 + leftSpan * 0.5 : 1.4 + i * (leftSpan / (pairs - 1));
                list.Add(new WallOpeningInput($"win-south-l{i}", "south", "window", uL, 1.15, 0.9, 1.35));
                list.Add(new WallOpeningInput($"win-south-r{i}", "south", "window", w - uL, 1.15, 0.9, 1.35));
            }
        }

        double northSpan = w - 2.8;
        if (northSpan >= 0.0)
        {
            int maxNorth = 1 + (int)Math.Floor(northSpan / 2.6);
            int nCount = Math.Min(maxNorth, bays);
            for (int i = 0; i < nCount; i++)
            {
                double u = nCount == 1 ? w * 0.5 : 1.4 + i * (northSpan / (nCount - 1));
                list.Add(new WallOpeningInput($"win-north-{i}", "north", "window", u, 1.15, 0.9, 1.35));
            }
        }
        return list;
    }

    private static string LoadMeta(string? corpusDir)
    {
        if (string.IsNullOrWhiteSpace(corpusDir)) return "";
        string p = Path.Combine(corpusDir, "metadata.json");
        try
        {
            if (!File.Exists(p)) return "";
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            var sb = new System.Text.StringBuilder();
            foreach (string k in new[] { "title", "building_type", "notes", "description" })
            {
                if (doc.RootElement.TryGetProperty(k, out var v))
                {
                    if (v.ValueKind == JsonValueKind.String) sb.Append(v.GetString()).Append(' ');
                    else if (v.ValueKind == JsonValueKind.Array)
                        foreach (var e in v.EnumerateArray()) if (e.ValueKind == JsonValueKind.String) sb.Append(e.GetString()).Append(' ');
                }
            }
            return sb.ToString();
        }
        catch { return ""; }
    }

    private static string LoadOcr(string? sheetsDir)
    {
        if (string.IsNullOrWhiteSpace(sheetsDir) || !Directory.Exists(sheetsDir)) return "";
        try
        {
            var sb = new System.Text.StringBuilder();
            foreach (string f in Directory.GetFiles(sheetsDir, "ocr.json", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(f));
                    var arr = doc.RootElement.TryGetProperty("tokens", out var t) ? t : (doc.RootElement.TryGetProperty("words", out var w) ? w : default);
                    if (arr.ValueKind == JsonValueKind.Array)
                        foreach (var e in arr.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("text", out var tx) && tx.ValueKind == JsonValueKind.String)
                                sb.Append(tx.GetString()).Append(' ');
                }
                catch { }
            }
            return sb.ToString();
        }
        catch { return ""; }
    }
}
