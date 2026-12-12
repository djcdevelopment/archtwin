using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class StlExporterSuite
{
    private const int MaxLoc = 160;

    private static ArchitecturalMassingIR BuildFixture()
    {
        var elements = new List<MassElement>
        {
            MassElement.BoxBounds("body-1", ElementRole.ExteriorWall, MaterialClass.Stone, 1,
                0.0, 12.0, 0.0, 3.2, 0.0, 8.0, "test:body"),
            MassElement.ExtrudedPoly("roof-gable", ElementRole.RoofSlope, MaterialClass.Shingle, 99,
                "x", 0.0, 12.0, [[0.0, 3.2], [8.0, 3.2], [4.0, 6.2]], "test:roof"),
            MassElement.Frustum("cupola-1", ElementRole.Dormer, MaterialClass.Timber, 99,
                4.5, 7.5, 3.5, 4.5, 3.5, 5.0, 7.0, 3.7, 4.3, 5.5, "test:cupola"),
        };

        var prov = new ProvenanceReceipt(
            Archive: "HABS",
            SurveyId: "HABS-STL-FIXTURE-01",
            BuildingId: "stl-fixture",
            SourceUrl: "https://example.invalid/stl-fixture",
            License: "Public Domain",
            SheetCitation: "Sheet 1",
            ReconciliationMaxDeltaMm: 3.0,
            ReconciliationGateMm: 25.0,
            SolverStatus: "CONVERGED",
            CompilationMethod: "parametric",
            EvidenceTags: ["fixture"],
            CompiledAtUtc: "2026-12-12T00:00:00Z",
            IrSha256: "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789");

        return new ArchitecturalMassingIR(
            ArchitecturalMassingIR.CurrentSchema,
            ArchitecturalMassingIR.RightHandedYUpMeters,
            "stl-fixture",
            "STL Test Fixture",
            "Watertight multi-primitive",
            prov,
            new EnvelopeSummary(12.0, 8.0, 3.2, 6.2, 36.87, "gable", 1),
            [new(1, "Level 1", 0.0), new(99, "Ridge", 6.2)],
            elements);
    }

    private readonly record struct StlTri(Vector3 N, Vector3 V0, Vector3 V1, Vector3 V2);

    private static Vector3 ReadVec(ReadOnlySpan<byte> span, int off) => new(
        BinaryPrimitives.ReadSingleLittleEndian(span.Slice(off, 4)),
        BinaryPrimitives.ReadSingleLittleEndian(span.Slice(off + 4, 4)),
        BinaryPrimitives.ReadSingleLittleEndian(span.Slice(off + 8, 4)));

    private static List<StlTri> ParseStlTriangles(byte[] stl)
    {
        uint count = BinaryPrimitives.ReadUInt32LittleEndian(stl.AsSpan(80, 4));
        var tris = new List<StlTri>((int)count);
        var span = stl.AsSpan();
        for (int i = 0; i < (int)count; i++)
        {
            int o = 84 + i * 50;
            tris.Add(new StlTri(ReadVec(span, o), ReadVec(span, o + 12), ReadVec(span, o + 24), ReadVec(span, o + 36)));
        }
        return tris;
    }

    private static bool IsFinite(Vector3 v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static double SignedVolume(List<StlTri> tris)
    {
        double vol6 = 0.0;
        foreach (var t in tris)
            vol6 += Vector3.Dot(t.V0, Vector3.Cross(t.V1, t.V2));
        return vol6 / 6.0;
    }

    private static (Vector3 Min, Vector3 Max) ComputeBounds(List<StlTri> tris)
    {
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var t in tris)
        {
            min = Vector3.Min(min, Vector3.Min(t.V0, Vector3.Min(t.V1, t.V2)));
            max = Vector3.Max(max, Vector3.Max(t.V0, Vector3.Max(t.V1, t.V2)));
        }
        return (min, max);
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

        var ir = BuildFixture();
        var expectedMeshes = SolidMeshBuilder.TriangulateAll(ir);
        var expectedAudit = SolidMeshBuilder.AuditWatertight(expectedMeshes);
        int expectedTris = expectedMeshes.Sum(m => m.Indices.Length / 3);

        byte[] stlDefault = [];
        List<StlTri> trisDefault = [];

        // Seed 1: binary_stl_format_header
        try
        {
            var e1 = new List<string>();
            int sp = 0;
            stlDefault = StlExporter.ExportBinaryStl(ir);
            int expectedLen = 84 + 50 * expectedTris;
            if (stlDefault.Length == expectedLen)
            {
                sp++;
                uint triCnt = BinaryPrimitives.ReadUInt32LittleEndian(stlDefault.AsSpan(80, 4));
                if (triCnt == (uint)expectedTris) sp++;
                else e1.Add($"triCount={triCnt} != {expectedTris}");

                string hdr = Encoding.ASCII.GetString(stlDefault, 0, 80);
                bool notAsciiSolid = !hdr.TrimStart().StartsWith("solid", StringComparison.OrdinalIgnoreCase);
                bool hasBrand = hdr.Contains("ArchTwin", StringComparison.Ordinal)
                    && hdr.Contains("1:100", StringComparison.Ordinal);
                if (notAsciiSolid && hasBrand) sp++;
                else e1.Add($"header invalid (notSolid={notAsciiSolid} hasArchTwinAndScale={hasBrand})");

                trisDefault = ParseStlTriangles(stlDefault);
            }
            else
            {
                e1.Add($"len={stlDefault.Length} != expected {expectedLen} (tris={expectedTris})");
            }
            Record("binary_stl_format_header", sp, 3, e1);
        }
        catch (Exception ex) { Record("binary_stl_format_header", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 2: normals_and_winding
        try
        {
            var e2 = new List<string>();
            int sp = 0;
            if (trisDefault.Count == 0)
            {
                Record("normals_and_winding", 0, 3, ["no triangles parsed from default STL"]);
            }
            else
            {
            int nonFinite = 0, badNormLen = 0, badWinding = 0;
            foreach (var t in trisDefault)
            {
                if (!IsFinite(t.N) || !IsFinite(t.V0) || !IsFinite(t.V1) || !IsFinite(t.V2))
                {
                    nonFinite++;
                    continue;
                }
                if (MathF.Abs(t.N.Length() - 1f) >= 0.01f) badNormLen++;
                var cross = Vector3.Cross(t.V1 - t.V0, t.V2 - t.V0);
                if (Vector3.Dot(t.N, cross) <= 0f) badWinding++;
            }
            if (nonFinite == 0) sp++;
            else e2.Add($"nonFinite={nonFinite}");

            if (badNormLen == 0) sp++;
            else e2.Add($"nonUnitNormals={badNormLen}/{trisDefault.Count}");

            if (badWinding == 0) sp++;
            else e2.Add($"invertedNormalWinding={badWinding}/{trisDefault.Count}");

            Record("normals_and_winding", sp, 3, e2);
            }
        }
        catch (Exception ex) { Record("normals_and_winding", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 3: scale_1_100_zup_buildplate
        try
        {
            var e3 = new List<string>();
            int sp = 0;
            if (trisDefault.Count == 0)
            {
                Record("scale_1_100_zup_buildplate", 0, 3, ["no triangles parsed from default STL"]);
            }
            else
            {
            var (bMin, bMax) = ComputeBounds(trisDefault);
            double extX = bMax.X - bMin.X;
            double extY = bMax.Y - bMin.Y;
            double extZ = bMax.Z - bMin.Z;
            double vol = SignedVolume(trisDefault);

            if (Math.Abs(bMin.Z) < 0.05) sp++;
            else e3.Add($"minZ={bMin.Z:F3}mm (must sit on build plate < 0.05mm)");

            bool extOk = Math.Abs(extX - ir.Envelope.WidthM * 10.0) <= 1.0
                && Math.Abs(extY - ir.Envelope.DepthM * 10.0) <= 1.0
                && Math.Abs(extZ - ir.Envelope.RidgeHeightM * 10.0) <= 1.0;
            if (extOk) sp++;
            else e3.Add($"extents=({extX:F1},{extY:F1},{extZ:F1})mm expect ({ir.Envelope.WidthM * 10:F1},{ir.Envelope.DepthM * 10:F1},{ir.Envelope.RidgeHeightM * 10:F1})mm");

            if (vol > 0.0) sp++;
            else e3.Add($"signedVolume={vol:F2} (must be > 0)");

            Record("scale_1_100_zup_buildplate", sp, 3, e3);
            }
        }
        catch (Exception ex) { Record("scale_1_100_zup_buildplate", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 4: scale_1_1_yup_mode
        try
        {
            var e4 = new List<string>();
            int sp = 0;
            byte[] stlRaw = StlExporter.ExportBinaryStl(ir, scaleDivisor: 1.0, zUpMillimeters: false);
            int expectedLen = 84 + 50 * expectedTris;
            if (stlRaw.Length == expectedLen)
            {
                sp++;
                var trisRaw = ParseStlTriangles(stlRaw);
                var (bMin, bMax) = ComputeBounds(trisRaw);
                bool boundsMatch = Vector3.Abs(bMin - expectedAudit.BoundsMin) is { X: <= 0.01f, Y: <= 0.01f, Z: <= 0.01f }
                    && Vector3.Abs(bMax - expectedAudit.BoundsMax) is { X: <= 0.01f, Y: <= 0.01f, Z: <= 0.01f };
                if (boundsMatch) sp++;
                else e4.Add($"bounds=[{bMin}..{bMax}] != expected [{expectedAudit.BoundsMin}..{expectedAudit.BoundsMax}]");

                double vol = SignedVolume(trisRaw);
                if (vol > 0.0) sp++;
                else e4.Add($"rawSignedVolume={vol:F2}<=0");
            }
            else
            {
                e4.Add($"rawLen={stlRaw.Length} != {expectedLen}");
            }
            Record("scale_1_1_yup_mode", sp, 3, e4);
        }
        catch (Exception ex) { Record("scale_1_1_yup_mode", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        // Seed 5: manifold_watertight_roundtrip
        try
        {
            var e5 = new List<string>();
            int sp = 0;
            if (trisDefault.Count == 0)
            {
                Record("manifold_watertight_roundtrip", 0, 1, ["no triangles parsed from default STL"]);
            }
            else
            {
            static (long X, long Y, long Z) Quant(Vector3 v) =>
                ((long)Math.Round(v.X * 1000.0), (long)Math.Round(v.Y * 1000.0), (long)Math.Round(v.Z * 1000.0));

            var edges = new Dictionary<((long, long, long), (long, long, long)), int>();
            int degen = 0;
            foreach (var t in trisDefault)
            {
                var a = Quant(t.V0);
                var b = Quant(t.V1);
                var c = Quant(t.V2);
                if (a == b || b == c || c == a)
                {
                    degen++;
                    continue;
                }
                foreach (var e in new[] { (a, b), (b, c), (c, a) })
                {
                    edges.TryGetValue(e, out int cnt);
                    edges[e] = cnt + 1;
                }
            }

            int boundaryEdges = 0;
            foreach (var kv in edges)
            {
                edges.TryGetValue((kv.Key.Item2, kv.Key.Item1), out int opp);
                if (kv.Value != opp) boundaryEdges++;
            }

            if (degen == 0 && boundaryEdges == 0 && edges.Count > 0) sp++;
            else e5.Add($"boundaryEdges={boundaryEdges} degen={degen} edges={edges.Count}");

            Record("manifold_watertight_roundtrip", sp, 1, e5);
            }
        }
        catch (Exception ex) { Record("manifold_watertight_roundtrip", 0, 1, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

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
