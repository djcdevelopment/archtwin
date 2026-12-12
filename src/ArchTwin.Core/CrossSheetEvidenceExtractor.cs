using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArchTwin.Core;

public sealed record SheetDimensionHint(int SheetIndex, string Role, string Text, double ValueM, double Confidence, string Axis);
public sealed record BuildingEvidencePacket(string BuildingId, string Title, string SourceUrl, int SheetCount, IReadOnlyList<SheetDimensionHint> Dimensions, string CompactPromptContext);
public sealed record ProposedDimension(string Kind, string View, double ValueMeters, double Weight, string EvidenceRef);

public static class CrossSheetEvidenceExtractor
{
    private static readonly HashSet<string> AllowedKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "plan_width", "plan_depth", "eave_height", "ridge_height", "section_rise", "roof_slope_deg"
    };

    private static readonly Regex ScaleTickRe = new(@"^\s*\d+(?:\.\d+)?\s*(?:M|FT\.?|FEET)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DatumLabelRe = new(@"\b(?:ROOF\s+PEAK|ROOF\s+RIDGE|PEAK\s+OF\s+RAFTERS|EDGE\s+OF\s+ROOF|ROOF\s+EDGE|TOP\s+OF\s+WALL|TOP\s+OF\s+PLATE|CEILING|CEIL\.\s*HT|C\.\s*H\.|CORBEL|THIRD\s+FLOOR|SECOND\s+FLOOR|FIRST\s+FLOOR|RIDGE|EAVE|PLATE|FLOOR|GRADE|DATUM)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private sealed record HintItem(SheetDimensionHint Hint, (double X0, double Y0, double X1, double Y1)? Region, string? DatumTag);
    private sealed record AuditSheet(int Index, string Title, string SourceUrl, string Role, int H, int V, int D, List<HintItem> Hints);
    private sealed record DatumLabel(string Text, double Cx, double Cy);

    public static BuildingEvidencePacket ExtractFromAuditDir(string buildingId, string ocrSheetsDir, string? corpusBuildingDir = null)
    {
        string title = buildingId;
        string sourceUrl = "";
        bool hasManifestTitle = false, hasManifestUrl = false;

        if (!string.IsNullOrWhiteSpace(corpusBuildingDir))
        {
            string manifestPath = Path.Combine(corpusBuildingDir, "manifest.json");
            if (File.Exists(manifestPath))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                    if (GetStr(doc.RootElement, "title") is { Length: > 0 } mt) { title = mt; hasManifestTitle = true; }
                    if ((GetStr(doc.RootElement, "loc_item_url") ?? GetStr(doc.RootElement, "source_url")) is { Length: > 0 } mu) { sourceUrl = mu; hasManifestUrl = true; }
                }
                catch { /* ignore malformed optional manifest */ }
            }
        }

        string root = ocrSheetsDir;
        if (!Directory.Exists(root) || !Directory.EnumerateDirectories(root, "sheet-*").Any())
        {
            string alt = Path.Combine(ocrSheetsDir, buildingId);
            if (Directory.Exists(alt)) root = alt;
        }

        var sheets = new List<AuditSheet>();
        if (Directory.Exists(root))
        {
            foreach (string dir in Directory.EnumerateDirectories(root, "sheet-*").OrderBy(d => d, StringComparer.Ordinal))
            {
                string auditPath = Path.Combine(dir, "audit.json");
                if (!File.Exists(auditPath)) continue;
                if (!int.TryParse(Path.GetFileName(dir).Replace("sheet-", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(auditPath));
                    var el = doc.RootElement;
                    string sTitle = GetStr(el, "building_title") ?? title;
                    string sUrl = GetStr(el, "source_url") ?? sourceUrl;
                    var roles = new List<string>();
                    AddRoles(roles, el, "ocr_role_signals");
                    AddRoles(roles, el, "catalog_role_hints");
                    string role = roles.Count > 0 ? string.Join("/", roles.Distinct(StringComparer.Ordinal)) : "unknown";

                    int h = 0, v = 0, d = 0;
                    var axisLookup = new Dictionary<string, string>(StringComparer.Ordinal);
                    if (el.TryGetProperty("cv", out var cv) && cv.ValueKind == JsonValueKind.Object)
                    {
                        if (cv.TryGetProperty("axis_counts", out var ac) && ac.ValueKind == JsonValueKind.Object)
                        {
                            h = GetInt(ac, "horizontal"); v = GetInt(ac, "vertical"); d = GetInt(ac, "diagonal");
                        }
                        if (cv.TryGetProperty("anchor_candidates", out var anchors) && anchors.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var a in anchors.EnumerateArray())
                            {
                                if (a.ValueKind != JsonValueKind.Object) continue;
                                string? dt = GetStr(a, "dimension_text");
                                if (string.IsNullOrEmpty(dt)) continue;
                                double vm = GetDbl(a, "value_m");
                                string? axis = a.TryGetProperty("line", out var line) && line.ValueKind == JsonValueKind.Object ? GetStr(line, "axis") : null;
                                if (string.IsNullOrEmpty(axis)) continue;
                                axisLookup.TryAdd(dt + "|" + Math.Round(vm, 4).ToString("0.0000", CultureInfo.InvariantCulture), axis);
                                axisLookup.TryAdd(dt, axis);
                            }
                        }
                    }

                    var hints = new List<HintItem>();
                    var seenVals = new List<double>();
                    bool IsDup(double vm) => seenVals.Any(x => Math.Abs(x - vm) <= 0.015);

                    // Pass 1: strict_dimensions
                    if (el.TryGetProperty("strict_dimensions", out var dims) && dims.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var dim in dims.EnumerateArray())
                        {
                            if (dim.ValueKind != JsonValueKind.Object) continue;
                            string? text = GetStr(dim, "text");
                            if (string.IsNullOrEmpty(text)) continue;
                            if (IsScaleOrNoise(text, null)) continue;
                            double valM = GetDbl(dim, "value_m");
                            double conf = GetDbl(dim, "confidence");
                            if (!double.IsFinite(valM) || valM <= 0.0) continue;
                            var reg = GetRegion(dim);
                            string key = text + "|" + Math.Round(valM, 4).ToString("0.0000", CultureInfo.InvariantCulture);
                            string axis = axisLookup.TryGetValue(key, out var ax1) ? ax1 : (axisLookup.TryGetValue(text, out var ax2) ? ax2 : "unknown");
                            seenVals.Add(valM);
                            hints.Add(new HintItem(new SheetDimensionHint(idx, role, text, valM, conf, axis), reg, null));

                            // Additional imperial tokens in same text (e.g. A x B or merged vertical tokens)
                            foreach (var (rawT, vm) in ParseImperialTokens(text))
                            {
                                if (Math.Abs(vm - valM) > 0.05 && !IsDup(vm))
                                {
                                    seenVals.Add(vm);
                                    hints.Add(new HintItem(new SheetDimensionHint(idx, role, rawT, vm, conf, axis), reg, null));
                                }
                            }
                        }
                    }

                    // Pass 2: suspicious_dimensions
                    if (el.TryGetProperty("suspicious_dimensions", out var susp) && susp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var dim in susp.EnumerateArray())
                        {
                            if (dim.ValueKind != JsonValueKind.Object) continue;
                            string? text = GetStr(dim, "text");
                            if (string.IsNullOrEmpty(text)) continue;
                            string? reason = GetStr(dim, "reason");
                            if (reason == "scale-legend-context") continue;
                            if (IsScaleOrNoise(text, reason)) continue;
                            double conf = GetDbl(dim, "confidence");
                            var reg = GetRegion(dim);
                            foreach (var (rawT, vm) in ParseImperialTokens(text))
                            {
                                if (!IsDup(vm))
                                {
                                    seenVals.Add(vm);
                                    hints.Add(new HintItem(new SheetDimensionHint(idx, role, rawT, vm, conf, "unknown"), reg, null));
                                }
                            }
                        }
                    }

                    // Pass 3: ocr.json tokens
                    string ocrPath = Path.Combine(dir, "ocr.json");
                    var datumLabels = new List<DatumLabel>();
                    if (File.Exists(ocrPath))
                    {
                        try
                        {
                            using var ocrDoc = JsonDocument.Parse(File.ReadAllText(ocrPath));
                            if (ocrDoc.RootElement.TryGetProperty("tokens", out var tokens) && tokens.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var tok in tokens.EnumerateArray())
                                {
                                    if (tok.ValueKind != JsonValueKind.Object) continue;
                                    string? text = GetStr(tok, "text");
                                    if (string.IsNullOrEmpty(text)) continue;
                                    double conf = GetDbl(tok, "confidence");
                                    var region = GetRegion(tok);

                                    // Collect datum labels
                                    if (DatumLabelRe.IsMatch(text))
                                    {
                                        string label = text.Trim();
                                        if (label.Length > 18) label = label[..18].TrimEnd();
                                        if (region is (double rx0, double ry0, double rx1, double ry1))
                                            datumLabels.Add(new DatumLabel(label, (rx0 + rx1) / 2.0, (ry0 + ry1) / 2.0));
                                    }

                                    if (IsScaleOrNoise(text, null)) continue;
                                    foreach (var (rawT, vm) in ParseImperialTokens(text))
                                    {
                                        if (!IsDup(vm))
                                        {
                                            seenVals.Add(vm);
                                            hints.Add(new HintItem(new SheetDimensionHint(idx, role, rawT, vm, conf, "unknown"), region, null));
                                        }
                                    }
                                }
                            }
                        }
                        catch { /* skip corrupt ocr.json */ }
                    }

                    // Spatial datum labeling & vertical-stack axis refinement
                    RefineAxesAndDatums(hints, role, datumLabels);

                    sheets.Add(new AuditSheet(idx, sTitle, sUrl, role, h, v, d, hints));
                }
                catch { /* skip corrupt sheet */ }
            }
        }

        sheets.Sort((a, b) => a.Index.CompareTo(b.Index));
        if (sheets.Count > 0)
        {
            if (!hasManifestTitle && !string.IsNullOrWhiteSpace(sheets[0].Title)) title = sheets[0].Title;
            if (!hasManifestUrl && !string.IsNullOrWhiteSpace(sheets[0].SourceUrl)) sourceUrl = sheets[0].SourceUrl;
        }

        var allDims = sheets.SelectMany(s => s.Hints.Select(h => h.Hint)).ToList();
        string context = BuildCompactContext(buildingId, title, sheets);
        return new BuildingEvidencePacket(buildingId, title, sourceUrl, sheets.Count, allDims, context);
    }

    public static IReadOnlyList<ProposedDimension> ParseGpuProposalJson(string llmResponseText)
    {
        if (string.IsNullOrWhiteSpace(llmResponseText)) return Array.Empty<ProposedDimension>();
        string payload = ExtractJsonPayload(llmResponseText);
        if (string.IsNullOrEmpty(payload)) return Array.Empty<ProposedDimension>();

        JsonElement root;
        try { using var doc = JsonDocument.Parse(payload); root = doc.RootElement.Clone(); }
        catch (JsonException) { return Array.Empty<ProposedDimension>(); }

        JsonElement arr;
        if (root.ValueKind == JsonValueKind.Array) arr = root;
        else if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("observations", out var obs) && obs.ValueKind == JsonValueKind.Array) arr = obs;
        else return Array.Empty<ProposedDimension>();

        var result = new List<ProposedDimension>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            string? kindRaw = GetStr(item, "kind");
            if (string.IsNullOrWhiteSpace(kindRaw)) continue;
            string kind = kindRaw.Trim().ToLowerInvariant();
            if (!AllowedKinds.Contains(kind)) continue;

            string view = GetStr(item, "view") is { Length: > 0 } vw ? vw.Trim() : "unknown";
            double val = GetDbl(item, "value_meters", "valueMeters");
            if (!double.IsFinite(val)) continue;
            if (kind == "roof_slope_deg" ? (val < 10.0 || val > 70.0) : (val < 0.5 || val > 120.0)) continue;

            double weight = GetDbl(item, "weight");
            if (!double.IsFinite(weight) || weight <= 0.0) weight = 1.0;
            string evRef = GetStr(item, "evidence_ref") ?? GetStr(item, "evidenceRef") ?? "";
            result.Add(new ProposedDimension(kind, view, val, weight, evRef));
        }
        return result;
    }

    public static IReadOnlyList<ProposedDimension> VerifyGrounded(
        IReadOnlyList<ProposedDimension> proposals,
        IReadOnlyList<SheetDimensionHint> hints,
        IReadOnlyList<double>? extraValues = null,
        double toleranceMeters = 0.25)
    {
        var pool = new List<double>();
        foreach (var h in hints)
            if (double.IsFinite(h.ValueM) && h.ValueM > 0) pool.Add(h.ValueM);
        if (extraValues is not null)
            foreach (var v in extraValues)
                if (double.IsFinite(v) && v > 0) pool.Add(v);

        var result = new List<ProposedDimension>();
        foreach (var p in proposals)
        {
            if (!double.IsFinite(p.ValueMeters) || p.ValueMeters <= 0) continue;
            if (p.Kind == "roof_slope_deg")
            {
                if (p.ValueMeters >= 10.0 && p.ValueMeters <= 70.0) result.Add(p);
                continue;
            }
            if (pool.Count == 0) continue;
            bool ok = false;
            foreach (double a in pool)
            {
                if (Math.Abs(a - p.ValueMeters) <= toleranceMeters) { ok = true; break; }
            }
            if (!ok && pool.Count >= 2)
            {
                for (int i = 0; i < pool.Count && !ok; i++)
                {
                    for (int j = i + 1; j < pool.Count && !ok; j++)
                    {
                        double a = pool[i], b = pool[j];
                        if (Math.Abs((a + b) - p.ValueMeters) <= toleranceMeters) ok = true;
                        else if (Math.Abs(Math.Abs(a - b) - p.ValueMeters) <= toleranceMeters) ok = true;
                    }
                }
            }
            if (ok) result.Add(p);
        }
        return result;
    }

    private static bool IsScaleOrNoise(string text, string? reason)
    {
        if (reason == "scale-legend-context") return true;
        string upper = text.ToUpperInvariant();
        string[] noiseTokens = { "SCALE", "=", "METERS", "METER", "CM", "MM", "O.C.", "JOIST", "RAFTER", "STUD", "BOARD", "SIDING", "SHINGLE", "TIMBER", "WEATHER", "SILL", "TROUGH" };
        foreach (string t in noiseTokens)
            if (upper.Contains(t, StringComparison.Ordinal)) return true;
        if (ScaleTickRe.IsMatch(text)) return true;
        // Garbled scale ratios: >= 2 foot-marks without x/× and contains 1'-0 or 1'-O
        int footMarks = CountFootMarks(text);
        if (footMarks >= 2 && !text.Contains('x') && !text.Contains('\u00D7'))
        {
            if (text.Contains("1'-0") || text.Contains("1'-O")) return true;
        }
        return false;
    }

    private static int CountFootMarks(string text)
    {
        int count = 0;
        for (int i = 0; i < text.Length; i++)
            if (text[i] == '\'' || text[i] == '\u2032' || text[i] == '\u2019') count++;
        return count;
    }

    private static (string raw, double meters)[] ParseImperialTokens(string text)
    {
        if (string.IsNullOrEmpty(text)) return Array.Empty<(string, double)>();
        string s = text;
        s = s.Replace("\u2032", "'").Replace("\u2019", "'");
        s = s.Replace("\u2033", "\"").Replace("\u201D", "\"").Replace("\u201C", "\"");
        s = s.Replace("\u2212", "-").Replace("\u2013", "-");
        s = s.Replace("\u00BD", " 1/2").Replace("\u00BC", " 1/4").Replace("\u00BE", " 3/4");
        // OCR I->1 and O->0 only adjacent to digits/feet-marks
        s = Regex.Replace(s, @"(\d)I(?=\d|')", "${1}1");
        s = Regex.Replace(s, @"(?<![A-Za-z])I(?=\d*')", "1");
        s = Regex.Replace(s, @"(['\-]\s*)I(?=\d|[\x22\u00B0*\s]|$)", "${1}1");
        s = Regex.Replace(s, @"(\d)O(?=\d|')", "${1}0");
        s = Regex.Replace(s, @"(['\-]\s*)O(?=\b|[\x22\u00B0*\s]|$)", "${1}0");

        var results = new List<(string, double)>();
        var covered = new bool[s.Length];

        // (a) explicit feet-mark patterns
        // F'-I"  F'-I  F'I°  F'-I n/d  F'-I*  F'-I n/d"
        // Also merged fraction: F'-I n/d where n/d has no space (e.g. 91/2, 111/2, 65/8, 73/4)
        var reA = new Regex(@"(\d{1,3})'\s*[-]?\s*(\d{1,2})(?:\s+(\d)/(\d{1,2}))?\s*[\x22\u00B0*]?");
        var reAMerged = new Regex(@"(\d{1,3})'\s*[-]?\s*(\d{1,2})(\d)/(\d{1,2})\s*[\x22\u00B0*]?");

        // Try merged fraction first (no space between inches and fraction)
        foreach (Match m in reAMerged.Matches(s))
        {
            if (m.Success)
            {
                int feet = int.Parse(m.Groups[1].Value);
                int inches = int.Parse(m.Groups[2].Value);
                int num = int.Parse(m.Groups[3].Value);
                int den = int.Parse(m.Groups[4].Value);
                if (feet >= 1 && feet <= 150 && inches >= 0 && inches <= 11 && den is 2 or 4 or 8 or 16 && num > 0 && num < den)
                {
                    double valM = (feet + (inches + (double)num / den) / 12.0) * 0.3048;
                    if (valM >= 0.5 && valM <= 120.0)
                    {
                        MarkCovered(covered, m.Index, m.Length);
                        results.Add((m.Value.Trim(), valM));
                    }
                }
            }
        }

        // Standard feet-mark with optional space before fraction
        foreach (Match m in reA.Matches(s))
        {
            if (!m.Success || covered[m.Index]) continue;
            int feet = int.Parse(m.Groups[1].Value);
            int inches = int.Parse(m.Groups[2].Value);
            double frac = 0;
            if (m.Groups[3].Success && m.Groups[4].Success)
            {
                int num = int.Parse(m.Groups[3].Value);
                int den = int.Parse(m.Groups[4].Value);
                if (den is 2 or 4 or 8 or 16 && num > 0 && num < den) frac = (double)num / den;
                else continue;
            }
            if (feet >= 1 && feet <= 150 && inches >= 0 && inches <= 11)
            {
                double valM = (feet + (inches + frac) / 12.0) * 0.3048;
                if (valM >= 0.5 && valM <= 120.0)
                {
                    MarkCovered(covered, m.Index, m.Length);
                    results.Add((m.Value.Trim(), valM));
                }
            }
        }

        // (b) missing-prime F-I disambiguated by trailing " / ° / * or fraction n/d (try merged fraction first, e.g. 19-73/4*)
        var reBMerged = new Regex(@"(\d{1,3})\s*-\s*(\d{1,2})(\d)/(\d{1,2})\s*[\x22\u00B0*]?");
        foreach (Match m in reBMerged.Matches(s))
        {
            if (!m.Success || covered[m.Index]) continue;
            int feet = int.Parse(m.Groups[1].Value);
            int inches = int.Parse(m.Groups[2].Value);
            int num = int.Parse(m.Groups[3].Value);
            int den = int.Parse(m.Groups[4].Value);
            if (feet >= 2 && feet <= 150 && inches >= 0 && inches <= 11 && den is 2 or 4 or 8 or 16 && num > 0 && num < den)
            {
                double valM = (feet + (inches + (double)num / den) / 12.0) * 0.3048;
                if (valM >= 0.5 && valM <= 120.0)
                {
                    MarkCovered(covered, m.Index, m.Length);
                    results.Add((m.Value.Trim(), valM));
                }
            }
        }

        var reB = new Regex(@"(\d{1,3})\s*-\s*(\d{1,2})(?:\s*(\d)/(\d{1,2}))?\s*[\x22\u00B0*]?");
        foreach (Match m in reB.Matches(s))
        {
            if (!m.Success || covered[m.Index]) continue;
            int feet = int.Parse(m.Groups[1].Value);
            int inches = int.Parse(m.Groups[2].Value);
            bool hasDisambiguator = m.Groups[3].Success || m.Value.TrimEnd().EndsWith('"') || m.Value.TrimEnd().EndsWith("\u00B0") || m.Value.TrimEnd().EndsWith('*');
            if (!hasDisambiguator) continue;
            double frac = 0;
            if (m.Groups[3].Success && m.Groups[4].Success)
            {
                int num = int.Parse(m.Groups[3].Value);
                int den = int.Parse(m.Groups[4].Value);
                if (den is 2 or 4 or 8 or 16 && num > 0 && num < den) frac = (double)num / den;
                else continue;
            }
            if (feet >= 2 && feet <= 150 && inches >= 0 && inches <= 11)
            {
                double valM = (feet + (inches + frac) / 12.0) * 0.3048;
                if (valM >= 0.5 && valM <= 120.0)
                {
                    MarkCovered(covered, m.Index, m.Length);
                    results.Add((m.Value.Trim(), valM));
                }
            }
        }

        return results.DistinctBy(x => x.Item1).ToArray();
    }

    private static void MarkCovered(bool[] covered, int start, int length)
    {
        for (int i = start; i < start + length && i < covered.Length; i++)
            covered[i] = true;
    }

    private static void RefineAxesAndDatums(List<HintItem> hints, string role, List<DatumLabel> datumLabels)
    {
        bool isElevSection = role.Contains("elevation", StringComparison.OrdinalIgnoreCase) || role.Contains("section", StringComparison.OrdinalIgnoreCase);
        bool isPureElevSection = isElevSection && !role.Contains("plan", StringComparison.OrdinalIgnoreCase);

        for (int i = 0; i < hints.Count; i++)
        {
            var item = hints[i];
            string axis = item.Hint.Axis;
            string? nearestDatum = null;

            if (item.Region is (double x0, double y0, double x1, double y1))
            {
                double cx = (x0 + x1) * 0.5, cy = (y0 + y1) * 0.5;
                double w = Math.Abs(x1 - x0), h = Math.Abs(y1 - y0);
                bool tall = h > w * 1.15;
                bool wide = w > h * 1.3;

                double bestDist = 0.085;
                foreach (var dl in datumLabels)
                {
                    double dist = Math.Sqrt((cx - dl.Cx) * (cx - dl.Cx) + (cy - dl.Cy) * (cy - dl.Cy));
                    if (dist <= bestDist) { bestDist = dist; nearestDatum = dl.Text; }
                }

                if (isElevSection)
                {
                    int colCount = 0;
                    for (int j = 0; j < hints.Count; j++)
                        if (hints[j].Region is (double ox0, double oy0, double ox1, double oy1)
                            && Math.Abs(((ox0 + ox1) * 0.5) - cx) <= 0.025
                            && (j == i || Math.Abs(((oy0 + oy1) * 0.5) - cy) >= 0.03))
                            colCount++;
                    int minStack = isPureElevSection ? 2 : 3;
                    if (tall || colCount >= minStack || (axis == "unknown" && nearestDatum is not null))
                        axis = "vertical";
                }
                if (axis == "unknown")
                {
                    if (tall) axis = "vertical";
                    else if (wide) axis = "horizontal";
                }
            }

            if (axis != item.Hint.Axis || nearestDatum is not null)
                hints[i] = item with { Hint = item.Hint with { Axis = axis }, DatumTag = nearestDatum };
        }
    }

    private static (double, double, double, double)? GetRegion(JsonElement el)
    {
        if (!el.TryGetProperty("region", out var r) || r.ValueKind != JsonValueKind.Array || r.GetArrayLength() < 4)
            return null;
        var vals = r.EnumerateArray().Take(4).Select(x => x.GetDouble()).ToArray();
        if (vals.Length < 4) return null;
        return (vals[0], vals[1], vals[2], vals[3]);
    }

    private static string BuildCompactContext(string buildingId, string title, List<AuditSheet> sheets)
    {
        const int budget = 2420;
        var sb = new StringBuilder(budget);
        sb.Append("Building: ").Append(buildingId);
        if (!string.IsNullOrEmpty(title)) sb.Append(" | ").Append(title);
        sb.Append(" | Sheets: ").Append(sheets.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
        if (sheets.Count == 0) return sb.ToString();

        // Separate sheets with hints from empty sheets
        var withHints = sheets.Where(s => s.Hints.Count > 0).ToList();
        var emptySheets = sheets.Where(s => s.Hints.Count == 0).ToList();

        // Empty sheets take minimal space
        foreach (var s in emptySheets)
        {
            if (sb.Length >= budget - 16) break;
            sb.Append('S').Append(s.Index.ToString(CultureInfo.InvariantCulture))
              .Append(" [").Append(s.Role).Append("] H=").Append(s.H).Append(" V=").Append(s.V).Append(" D=").Append(s.D).Append(" | -\n");
        }

        if (withHints.Count == 0) return sb.ToString();

        int remaining = budget - sb.Length;
        int perSheet = Math.Max(60, remaining / withHints.Count);

        foreach (var s in withHints)
        {
            if (sb.Length >= budget - 16) break;
            sb.Append('S').Append(s.Index.ToString(CultureInfo.InvariantCulture))
              .Append(" [").Append(s.Role).Append("] H=").Append(s.H).Append(" V=").Append(s.V).Append(" D=").Append(s.D).Append(" | ");

            bool isElevSection = s.Role.Contains("elevation", StringComparison.OrdinalIgnoreCase) || s.Role.Contains("section", StringComparison.OrdinalIgnoreCase);

            // Sort: (1) datum-tagged or vertical elev/section hints >= 1.5m first, (2) largest >= 2.0m, (3) rest
            var sorted = s.Hints
                .Select(h => (Item: h, Priority: ((h.DatumTag is not null || h.Hint.Axis == "vertical") && h.Hint.ValueM >= 1.5 && isElevSection) ? 0 : (h.Hint.ValueM >= 2.0 ? 1 : 2)))
                .OrderBy(x => x.Priority)
                .ThenByDescending(x => x.Item.Hint.ValueM)
                .Select(x => x.Item)
                .ToList();

            int maxDims = Math.Max(2, (perSheet - 24) / 26);
            int written = 0;
            foreach (var item in sorted.Take(maxDims))
            {
                var hint = item.Hint;
                string dtag = string.IsNullOrEmpty(item.DatumTag) ? "" : ",@" + item.DatumTag;
                string entry = (written > 0 ? "; " : "") + hint.Text + "=" + hint.ValueM.ToString("0.000", CultureInfo.InvariantCulture)
                    + "m[" + hint.Axis + dtag + "]";
                if (sb.Length + entry.Length + 2 > budget) break;
                sb.Append(entry);
                written++;
            }
            sb.Append('\n');
        }
        if (sb.Length > budget) sb.Length = budget;
        return sb.ToString();
    }

    private static string ExtractJsonPayload(string text)
    {
        string s = text.Trim();
        int f0 = s.IndexOf("```", StringComparison.Ordinal);
        if (f0 >= 0)
        {
            int nl = s.IndexOf('\n', f0 + 3);
            int start0 = nl >= 0 ? nl + 1 : f0 + 3;
            int f1 = s.IndexOf("```", start0, StringComparison.Ordinal);
            if (f1 > start0) s = s[start0..f1].Trim();
        }
        int oi = s.IndexOf('{'), ai = s.IndexOf('[');
        if (oi < 0 && ai < 0) return "";
        int start = (oi >= 0 && (ai < 0 || oi < ai)) ? oi : ai;
        char open = s[start], close = open == '{' ? '}' : ']';
        int depth = 0; bool inStr = false, esc = false;
        for (int i = start; i < s.Length; i++)
        {
            char c = s[i];
            if (inStr) { if (esc) esc = false; else if (c == '\\') esc = true; else if (c == '"') inStr = false; }
            else if (c == '"') inStr = true;
            else if (c == open) depth++;
            else if (c == close && --depth == 0) return s[start..(i + 1)];
        }
        return "";
    }

    private static void AddRoles(List<string> list, JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var arr) || arr.ValueKind != JsonValueKind.Array) return;
        foreach (var item in arr.EnumerateArray())
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } v && !string.IsNullOrWhiteSpace(v))
                list.Add(v);
    }

    private static string? GetStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static int GetInt(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out int v) ? v : 0;

    private static double GetDbl(JsonElement el, string prop1, string? prop2 = null)
    {
        if (el.TryGetProperty(prop1, out var p) && p.ValueKind == JsonValueKind.Number) return p.GetDouble();
        if (prop2 is not null && el.TryGetProperty(prop2, out var p2) && p2.ValueKind == JsonValueKind.Number) return p2.GetDouble();
        return double.NaN;
    }
}
