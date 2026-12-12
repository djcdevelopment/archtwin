using System.Globalization;
using System.Numerics;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class ObjExporterSuite
{
    private const int MaxLoc = 150;

    private static ArchitecturalMassingIR BuildFixture()
    {
        var elements = new List<MassElement>
        {
            MassElement.BoxBounds("fnd-1", ElementRole.Foundation, MaterialClass.Stone, 0,
                0.0, 10.0, 0.0, 0.4, 0.0, 8.0, "test:fnd"),
            MassElement.BoxBounds("wall-n", ElementRole.ExteriorWall, MaterialClass.Timber, 1,
                0.0, 10.0, 0.4, 3.2, 0.0, 0.3, "test:wall"),
            MassElement.BoxBounds("win-glass", ElementRole.OpeningFrame, MaterialClass.Glass, 1,
                4.2, 5.8, 1.3, 2.6, 7.8, 8.0, "test:glass"),
            MassElement.BoxBounds("hearth-1", ElementRole.Hearth, MaterialClass.HearthMasonry, 1,
                1.0, 2.2, 0.4, 1.6, 3.0, 5.0, "test:hearth"),
            MassElement.ExtrudedPoly("gable-w", ElementRole.GableEnd, MaterialClass.Timber, 99,
                "x", 0.0, 0.3, [[0.0, 3.2], [8.0, 3.2], [4.0, 6.2]], "test:gable"),
            MassElement.Frustum("roof-hip", ElementRole.RoofSlope, MaterialClass.Shingle, 99,
                0.0, 10.0, 0.0, 8.0, 3.2, 2.0, 8.0, 3.9, 4.1, 6.2, "test:roof"),
        };

        var prov = new ProvenanceReceipt(
            Archive: "HABS",
            SurveyId: "HABS-OBJ-FIXTURE-01",
            BuildingId: "obj-fixture",
            SourceUrl: "https://example.invalid/obj-fixture",
            License: "Public Domain",
            SheetCitation: "Sheet 1",
            ReconciliationMaxDeltaMm: 4.5,
            ReconciliationGateMm: 25.0,
            SolverStatus: "CONVERGED",
            CompilationMethod: "parametric",
            EvidenceTags: ["fixture"],
            CompiledAtUtc: "2026-12-12T00:00:00Z",
            IrSha256: "11223344556677889900aabbccddeeff11223344556677889900aabbccddeeff");

        return new ArchitecturalMassingIR(
            ArchitecturalMassingIR.CurrentSchema,
            ArchitecturalMassingIR.RightHandedYUpMeters,
            "obj-fixture",
            "OBJ Test Fixture",
            "Multi-group multi-material",
            prov,
            new EnvelopeSummary(10.0, 8.0, 3.2, 6.2, 36.87, "hip", 1),
            [new(0, "Foundation", 0.0), new(1, "Level 1", 0.4), new(99, "Ridge", 6.2)],
            elements);
    }

    private static bool TryParseFloat(string s, out float value) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);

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

        var ir = BuildFixture();
        var expectedMeshes = SolidMeshBuilder.TriangulateAll(ir);
        var expectedAudit = SolidMeshBuilder.AuditWatertight(expectedMeshes);
        int expectedTris = expectedMeshes.Sum(m => m.Indices.Length / 3);
        const string mtlName = "archtwin_test.mtl";

        ObjExportResult res = new("", "");
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var groups = new HashSet<string>(StringComparer.Ordinal);
        var usedMtls = new HashSet<string>(StringComparer.Ordinal);
        var definedMtls = new Dictionary<string, (float R, float G, float B)?>(StringComparer.Ordinal);
        int faceTris = 0, badFaceIdx = 0, missingNormRef = 0, badVecLines = 0;
        bool hasComment = false, hasMtllib = false, hasObject = false;

        try
        {
            res = ObjExporter.Export(ir, mtlName);

            foreach (var rawLine in (res.ObjText ?? "").Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith('#'))
                {
                    if (line.Contains(ir.Provenance.SurveyId, StringComparison.OrdinalIgnoreCase)
                        || line.Contains(ir.BuildingId, StringComparison.OrdinalIgnoreCase)
                        || line.Contains("ArchTwin", StringComparison.OrdinalIgnoreCase))
                    {
                        hasComment = true;
                    }
                    continue;
                }

                var tok = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (tok.Length == 0) continue;
                switch (tok[0])
                {
                    case "mtllib" when tok.Length >= 2 && tok[1] == mtlName:
                        hasMtllib = true;
                        break;
                    case "o" when tok.Length >= 2 && tok[1].Contains(ir.BuildingId, StringComparison.OrdinalIgnoreCase):
                        hasObject = true;
                        break;
                    case "g" when tok.Length >= 2:
                        groups.Add(string.Join(" ", tok.Skip(1)));
                        break;
                    case "usemtl" when tok.Length >= 2:
                        usedMtls.Add(tok[1]);
                        break;
                    case "v":
                        if (tok.Length >= 4 && TryParseFloat(tok[1], out float vx)
                            && TryParseFloat(tok[2], out float vy) && TryParseFloat(tok[3], out float vz))
                            verts.Add(new Vector3(vx, vy, vz));
                        else
                            badVecLines++;
                        break;
                    case "vn":
                        if (tok.Length >= 4 && TryParseFloat(tok[1], out float nx)
                            && TryParseFloat(tok[2], out float ny) && TryParseFloat(tok[3], out float nz))
                            norms.Add(new Vector3(nx, ny, nz));
                        else
                            badVecLines++;
                        break;
                    case "f" when tok.Length >= 4:
                        faceTris += tok.Length - 3;
                        for (int k = 1; k < tok.Length; k++)
                        {
                            var segs = tok[k].Split('/');
                            if (!int.TryParse(segs[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int vi)
                                || vi < 1 || vi > verts.Count)
                                badFaceIdx++;

                            if (segs.Length >= 3 && segs[2].Length > 0)
                            {
                                if (!int.TryParse(segs[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ni)
                                    || ni < 1 || ni > norms.Count)
                                    badFaceIdx++;
                            }
                            else
                            {
                                missingNormRef++;
                            }
                        }
                        break;
                }
            }

            string? curMtl = null;
            foreach (var rawLine in (res.MtlText ?? "").Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                var tok = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (tok.Length >= 2 && tok[0] == "newmtl")
                {
                    curMtl = tok[1];
                    definedMtls.TryAdd(curMtl, null);
                }
                else if (curMtl is not null && tok.Length >= 4 && tok[0] == "Kd"
                    && TryParseFloat(tok[1], out float r) && TryParseFloat(tok[2], out float g) && TryParseFloat(tok[3], out float b))
                {
                    definedMtls[curMtl] = (r, g, b);
                }
            }
        }
        catch (Exception ex)
        {
            string msg = $"export threw {ex.GetType().Name}: {ex.Message}";
            foreach (var name in new[] { "headers_and_mtl_link", "face_and_vertex_parity", "bounds_and_normals_valid", "mtl_colors_match_palette", "multiple_groups_and_roles" })
                Record(name, 0, 1, [msg]);
            return (0.0, false, seedScores, $"FAIL(0/5 loc={candidateLoc}): {msg}");
        }

        // Seed 1: headers_and_mtl_link
        {
            var e1 = new List<string>();
            int sp = 0;
            if (hasComment && hasMtllib && hasObject) sp++;
            else e1.Add($"hdr comment={hasComment} mtllib={hasMtllib} object={hasObject}");

            if (groups.Count >= 1 && usedMtls.Count >= 1) sp++;
            else e1.Add($"groups={groups.Count} usemtl={usedMtls.Count}");

            var missingMtls = usedMtls.Where(u => !definedMtls.ContainsKey(u)).ToList();
            if (usedMtls.Count >= 1 && missingMtls.Count == 0) sp++;
            else e1.Add(usedMtls.Count == 0 ? "no usemtl declarations" : $"undefinedMtls=[{string.Join(",", missingMtls)}]");

            Record("headers_and_mtl_link", sp, 3, e1);
        }

        // Seed 2: face_and_vertex_parity
        {
            var e2 = new List<string>();
            int sp = 0;
            if (faceTris == expectedTris) sp++;
            else e2.Add($"faceTris={faceTris} != expected={expectedTris}");

            if (verts.Count > 0 && norms.Count > 0 && badVecLines == 0) sp++;
            else e2.Add($"verts={verts.Count} norms={norms.Count} badVec={badVecLines}");

            if (badFaceIdx == 0 && missingNormRef == 0 && faceTris > 0) sp++;
            else e2.Add(faceTris == 0 ? "no faces emitted" : $"badFaceIdx={badFaceIdx} missingNormRef={missingNormRef}");

            Record("face_and_vertex_parity", sp, 3, e2);
        }

        // Seed 3: bounds_and_normals_valid
        {
            var e3 = new List<string>();
            int sp = 0;
            if (verts.Count > 0)
            {
                var bMin = new Vector3(float.PositiveInfinity);
                var bMax = new Vector3(float.NegativeInfinity);
                foreach (var v in verts)
                {
                    bMin = Vector3.Min(bMin, v);
                    bMax = Vector3.Max(bMax, v);
                }
                bool boundsMatch = Vector3.Abs(bMin - expectedAudit.BoundsMin) is { X: <= 0.01f, Y: <= 0.01f, Z: <= 0.01f }
                    && Vector3.Abs(bMax - expectedAudit.BoundsMax) is { X: <= 0.01f, Y: <= 0.01f, Z: <= 0.01f };
                if (boundsMatch) sp++;
                else e3.Add($"bounds=[{bMin}..{bMax}] != expected [{expectedAudit.BoundsMin}..{expectedAudit.BoundsMax}]");
            }
            else
            {
                e3.Add("no vertices");
            }

            int badNorms = norms.Count(n => MathF.Abs(n.Length() - 1f) > 0.05f);
            if (norms.Count >= 6 && badNorms == 0) sp++;
            else e3.Add($"norms={norms.Count}(>=6) nonUnit={badNorms}");

            Record("bounds_and_normals_valid", sp, 2, e3);
        }

        // Seed 4: mtl_colors_match_palette
        {
            var e4 = new List<string>();
            int sp = 0;
            string[] expectedMats =
            [
                MaterialClass.Stone,
                MaterialClass.Timber,
                MaterialClass.Glass,
                MaterialClass.HearthMasonry,
                MaterialClass.Shingle,
            ];
            var kdList = definedMtls.Values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
            foreach (string matName in expectedMats)
            {
                var vis = MaterialPalette.Get(matName);
                bool found = kdList.Any(c =>
                    MathF.Abs(c.R - vis.R) <= 0.05f &&
                    MathF.Abs(c.G - vis.G) <= 0.05f &&
                    MathF.Abs(c.B - vis.B) <= 0.05f);
                if (found) sp++;
                else e4.Add($"missing Kd for {matName} ({vis.R:F2},{vis.G:F2},{vis.B:F2})");
            }
            Record("mtl_colors_match_palette", sp, expectedMats.Length, e4);
        }

        // Seed 5: multiple_groups_and_roles
        {
            var e5 = new List<string>();
            int sp = 0;
            if (groups.Count >= 3) sp++;
            else e5.Add($"groups={groups.Count}<3");

            if (usedMtls.Count >= 3) sp++;
            else e5.Add($"usemtl={usedMtls.Count}<3");

            Record("multiple_groups_and_roles", sp, 2, e5);
        }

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
