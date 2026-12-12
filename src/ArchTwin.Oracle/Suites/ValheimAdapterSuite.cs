using System.Globalization;
using System.Text.RegularExpressions;
using ArchTwin.Adapters.Valheim;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class ValheimAdapterSuite
{
    private const int MaxLoc = 160;
    private static readonly Regex PrefabNameRe = new("^[A-Za-z][A-Za-z0-9_]*$", RegexOptions.Compiled);

    private static ArchitecturalMassingIR BuildFixture(string id, string title, double w, double d, double eave, double ridge)
    {
        var elements = new List<MassElement>
        {
            MassElement.BoxBounds("floor-1", ElementRole.FloorSlab, MaterialClass.Timber, 1,
                0.0, w, 0.0, 0.25, 0.0, d, "test:floor"),
            MassElement.BoxBounds("wall-s-stone", ElementRole.ExteriorWall, MaterialClass.Stone, 1,
                0.0, w, 0.25, eave, d - 0.3, d, "test:wall-s"),
            MassElement.BoxBounds("wall-n-stone", ElementRole.ExteriorWall, MaterialClass.Stone, 1,
                0.0, w, 0.25, eave, 0.0, 0.3, "test:wall-n"),
            MassElement.BoxBounds("wall-w-timber", ElementRole.ExteriorWall, MaterialClass.Timber, 1,
                0.0, 0.3, 0.25, eave, 0.3, d - 0.3, "test:wall-w"),
            MassElement.BoxBounds("wall-e-timber", ElementRole.ExteriorWall, MaterialClass.Timber, 1,
                w - 0.3, w, 0.25, eave, 0.3, d - 0.3, "test:wall-e"),
            MassElement.BoxBounds("hearth-1", ElementRole.Hearth, MaterialClass.HearthMasonry, 1,
                1.0, 2.5, 0.25, 1.0, d * 0.4, d * 0.6, "test:hearth"),
            MassElement.BoxBounds("stair-1", ElementRole.Stair, MaterialClass.Timber, 1,
                w * 0.5, w * 0.5 + 1.2, 0.25, 1.5, d * 0.3, d * 0.5, "test:stair"),
            MassElement.BoxBounds("col-1", ElementRole.Column, MaterialClass.Timber, 1,
                w * 0.25, w * 0.25 + 0.3, 0.25, eave, d + 0.8, d + 1.1, "test:col"),
            MassElement.ExtrudedPoly("roof-1", ElementRole.RoofSlope, MaterialClass.Shingle, 99,
                "x", 0.0, w, [[0.0, eave], [d, eave], [d * 0.5, ridge]], "test:roof"),
        };

        var prov = new ProvenanceReceipt(
            Archive: "HABS",
            SurveyId: "TEST-VAL-" + id,
            BuildingId: id,
            SourceUrl: "https://example.invalid/" + id,
            License: "Public Domain",
            SheetCitation: "Sheet 1",
            ReconciliationMaxDeltaMm: 5.0,
            ReconciliationGateMm: 25.0,
            SolverStatus: "CONVERGED",
            CompilationMethod: "parametric",
            EvidenceTags: ["adapter-test"],
            CompiledAtUtc: "2026-12-12T00:00:00Z",
            IrSha256: "2233445566778899001122334455667788990011223344556677889900112233");

        return new ArchitecturalMassingIR(
            ArchitecturalMassingIR.CurrentSchema,
            ArchitecturalMassingIR.RightHandedYUpMeters,
            id, title, "Adapter fixture", prov,
            new EnvelopeSummary(w, d, eave, ridge, 35.0, "gable", 1),
            [new(1, "Level 1", 0.0), new(99, "Ridge", ridge)],
            elements);
    }

    private readonly record struct PieceRow(string Prefab, float X, float Y, float Z, float Qx, float Qy, float Qz, float Qw);

    private static (List<string> HeaderLines, List<PieceRow> Pieces, int BadRows) ParseBlueprint(string text)
    {
        var header = new List<string>();
        var pieces = new List<PieceRow>();
        int badRows = 0;
        bool inPieces = false;

        foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;

            if (line.StartsWith('#'))
            {
                if (line.Equals("#Pieces", StringComparison.OrdinalIgnoreCase))
                {
                    inPieces = true;
                    header.Add(line);
                }
                else if (inPieces)
                {
                    inPieces = false;
                }
                else
                {
                    header.Add(line);
                }
                continue;
            }

            if (!inPieces) continue;

            var parts = line.Split(';');
            if (!(parts.Length >= 10
                && PrefabNameRe.IsMatch(parts[0])
                && parts[1].Length == 0
                && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                && float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
                && float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float z)
                && float.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float qx)
                && float.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out float qy)
                && float.TryParse(parts[7], NumberStyles.Float, CultureInfo.InvariantCulture, out float qz)
                && float.TryParse(parts[8], NumberStyles.Float, CultureInfo.InvariantCulture, out float qw)
                && float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z)
                && float.IsFinite(qx) && float.IsFinite(qy) && float.IsFinite(qz) && float.IsFinite(qw)))
            {
                badRows++;
                continue;
            }

            float qLen = MathF.Sqrt(qx * qx + qy * qy + qz * qz + qw * qw);
            if (qLen < 0.98f || qLen > 1.02f)
            {
                badRows++;
                continue;
            }
            pieces.Add(new PieceRow(parts[0], x, y, z, qx, qy, qz, qw));
        }

        return (header, pieces, badRows);
    }

    public static (double Score, bool Passed, Dictionary<string, double> SeedScores, string Details) Run(
        Dictionary<string, string> paths,
        string? candidateTargetName,
        int candidateLoc)
    {
        _ = paths;
        _ = candidateTargetName;

        var seedScores = new Dictionary<string, double>(StringComparer.Ordinal);
        var errs = new List<string>();
        int passedCount = 0;

        void Record(string name, int subPassed, int subTotal, List<string> seedErrs)
        {
            bool ok = subPassed == subTotal && seedErrs.Count == 0;
            double s = ok ? 1.0 : Math.Round(0.85 * subPassed / Math.Max(1, subTotal), 4);
            seedScores[name] = s;
            if (ok) passedCount++;
            else errs.Add($"{name}: {string.Join(", ", seedErrs)}");
        }

        var irA = BuildFixture("hall-alpha", "Alpha Timber Hall", 12.0, 8.0, 3.2, 6.2);
        var irB = BuildFixture("manor-beta", "Beta Stone Manor", 20.0, 14.0, 5.0, 9.5);

        string bpA1 = "";
        List<string> hdrA = [];
        List<PieceRow> piecesA = [];
        int badRowsA = 0;

        try
        {
            bpA1 = ValheimBlueprintAdapter.ExportBlueprint(irA);
            (hdrA, piecesA, badRowsA) = ParseBlueprint(bpA1);
        }
        catch (Exception ex)
        {
            string msg = $"ExportBlueprint threw {ex.GetType().Name}: {ex.Message}";
            foreach (var name in new[] { "planbuild_header", "valid_piece_rows", "role_material_mapping", "bounds_correspondence", "zero_hardcoded_ids_determinism" })
                Record(name, 0, 1, [msg]);
            return (0.0, false, seedScores, $"FAIL(0/5 loc={candidateLoc}): {msg}");
        }

        // Seed 1: planbuild_header
        {
            var e1 = new List<string>();
            int sp = 0;
            bool startsName = hdrA.Count > 0 && hdrA[0].StartsWith("#Name:", StringComparison.Ordinal);
            bool hasCreator = hdrA.Any(l => l.Equals("#Creator:ArchTwin", StringComparison.Ordinal)
                || (l.StartsWith("#Creator:", StringComparison.Ordinal) && l["#Creator:".Length..].Trim() == "ArchTwin"));
            bool hasDesc = hdrA.Any(l => l.StartsWith("#Description:", StringComparison.Ordinal));
            bool hasCat = hdrA.Any(l => l.StartsWith("#Category:", StringComparison.Ordinal));
            bool hasPieces = hdrA.Any(l => l.Equals("#Pieces", StringComparison.Ordinal));

            if (startsName && hasCreator) sp++;
            else e1.Add($"startsName={startsName} creatorArchTwin={hasCreator}");

            if (hasDesc && hasCat && hasPieces) sp++;
            else e1.Add($"desc={hasDesc} cat={hasCat} piecesHdr={hasPieces}");

            Record("planbuild_header", sp, 2, e1);
        }

        // Seed 2: valid_piece_rows
        {
            var e2 = new List<string>();
            int sp = 0;
            if (piecesA.Count >= 10) sp++;
            else e2.Add($"pieceCount={piecesA.Count}<10");

            if (badRowsA == 0 && piecesA.Count > 0) sp++;
            else e2.Add($"validPieces={piecesA.Count} badPieceRows={badRowsA}");

            Record("valid_piece_rows", sp, 2, e2);
        }

        // Seed 3: role_material_mapping
        {
            var e3 = new List<string>();
            int sp = 0;
            var prefabs = piecesA.Select(p => p.Prefab).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            string? floorP = prefabs.FirstOrDefault(p => p.Contains("floor", StringComparison.OrdinalIgnoreCase));
            string? stoneWallP = prefabs.FirstOrDefault(p => p.Contains("stone", StringComparison.OrdinalIgnoreCase) && p.Contains("wall", StringComparison.OrdinalIgnoreCase));
            string? roofP = prefabs.FirstOrDefault(p => p.Contains("roof", StringComparison.OrdinalIgnoreCase));
            string? hearthP = prefabs.FirstOrDefault(p => p.Contains("hearth", StringComparison.OrdinalIgnoreCase));
            string? stairP = prefabs.FirstOrDefault(p => p.Contains("stair", StringComparison.OrdinalIgnoreCase));

            if (floorP is not null) sp++; else e3.Add("missing floor prefab");
            if (stoneWallP is not null) sp++; else e3.Add("missing stone wall prefab");
            if (roofP is not null) sp++; else e3.Add("missing roof prefab");
            if (hearthP is not null) sp++; else e3.Add("missing hearth prefab");
            if (stairP is not null) sp++; else e3.Add("missing stair prefab");

            int distinctMatched = new[] { floorP, stoneWallP, roofP, hearthP, stairP }
                .Where(p => p is not null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
            if (distinctMatched >= 5) sp++;
            else e3.Add($"distinctMappedPrefabs={distinctMatched}<5 (all=[{string.Join(",", prefabs.Take(8))}])");

            Record("role_material_mapping", sp, 6, e3);
        }

        // Seed 4: bounds_correspondence
        {
            var e4 = new List<string>();
            int sp = 0;
            if (piecesA.Count >= 2)
            {
                float spanX = piecesA.Max(p => p.X) - piecesA.Min(p => p.X);
                float spanY = piecesA.Max(p => p.Y) - piecesA.Min(p => p.Y);
                float spanZ = piecesA.Max(p => p.Z) - piecesA.Min(p => p.Z);

                if (Math.Abs(spanX - 12.0f) <= 3.0f) sp++;
                else e4.Add($"spanX={spanX:F2} expect 12.0±3.0");

                if (Math.Abs(spanZ - 8.0f) <= 3.0f) sp++;
                else e4.Add($"spanZ={spanZ:F2} expect 8.0±3.0");

                if (Math.Abs(spanY - 6.2f) <= 3.0f) sp++;
                else e4.Add($"spanY={spanY:F2} expect 6.2±3.0");
            }
            else
            {
                e4.Add("too few pieces to measure bounds");
            }
            Record("bounds_correspondence", sp, 3, e4);
        }

        // Seed 5: zero_hardcoded_ids_determinism
        try
        {
            var e5 = new List<string>();
            int sp = 0;
            string bpA2 = ValheimBlueprintAdapter.ExportBlueprint(irA);
            if (string.Equals(bpA1, bpA2, StringComparison.Ordinal) && piecesA.Count >= 1) sp++;
            else e5.Add(piecesA.Count == 0 ? "no pieces emitted for determinism check" : "non-deterministic output on repeated calls");

            string bpB = ValheimBlueprintAdapter.ExportBlueprint(irB);
            var (hdrB, piecesB, badRowsB) = ParseBlueprint(bpB);
            bool bValid = piecesB.Count >= 15 && badRowsB == 0;
            if (bValid) sp++;
            else e5.Add($"secondBuilding pieces={piecesB.Count} badRows={badRowsB}");

            bool scalesOk = false;
            if (piecesA.Count >= 2 && piecesB.Count >= 2)
            {
                float spanXA = piecesA.Max(p => p.X) - piecesA.Min(p => p.X);
                float spanZA = piecesA.Max(p => p.Z) - piecesA.Min(p => p.Z);
                float spanYA = piecesA.Max(p => p.Y) - piecesA.Min(p => p.Y);
                float spanXB = piecesB.Max(p => p.X) - piecesB.Min(p => p.X);
                float spanZB = piecesB.Max(p => p.Z) - piecesB.Min(p => p.Z);
                float spanYB = piecesB.Max(p => p.Y) - piecesB.Min(p => p.Y);
                scalesOk = spanXB > spanXA + 4.0f && spanZB > spanZA + 3.0f && spanYB > spanYA + 1.5f;
            }
            bool nameUpdated = hdrB.Count > 0 && !bpB.Contains("hall-alpha", StringComparison.OrdinalIgnoreCase)
                && (hdrB[0].Contains("manor-beta", StringComparison.OrdinalIgnoreCase)
                    || hdrB[0].Contains("Beta", StringComparison.OrdinalIgnoreCase));
            if (scalesOk && nameUpdated) sp++;
            else e5.Add($"dynamicScaling={scalesOk} nameUpdated={nameUpdated}");

            Record("zero_hardcoded_ids_determinism", sp, 3, e5);
        }
        catch (Exception ex) { Record("zero_hardcoded_ids_determinism", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        bool allPassed = passedCount == 5 && errs.Count == 0;
        double bonus = allPassed && candidateLoc > 0 && candidateLoc <= MaxLoc
            ? Math.Round(0.03 * Math.Clamp((double)(MaxLoc - candidateLoc) / MaxLoc, 0.0, 1.0), 4)
            : 0.0;
        double totalScore = allPassed
            ? Math.Round(1.0 + bonus, 4)
            : Math.Round(Math.Min(0.95, seedScores.Values.Sum() * 0.20), 4);

        string details = allPassed
            ? $"PASS({passedCount}/5 loc={candidateLoc} bonus=+{bonus:F4})"
            : $"FAIL({passedCount}/5 loc={candidateLoc}): {string.Join(" | ", errs)}";
        return (totalScore, allPassed, seedScores, details);
    }
}
