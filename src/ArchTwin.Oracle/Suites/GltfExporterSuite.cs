using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using ArchTwin.Core;

namespace ArchTwin.Oracle.Suites;

public static class GltfExporterSuite
{
    private const int MaxLoc = 210;
    private const uint GlbMagic = 0x46546C67u;
    private const uint ChunkJson = 0x4E4F534Au;
    private const uint ChunkBin = 0x004E4942u;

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
            SurveyId: "HABS-GLTF-FIXTURE-01",
            BuildingId: "gltf-fixture",
            SourceUrl: "https://example.invalid/gltf-fixture",
            License: "Public Domain",
            SheetCitation: "Sheet 1",
            ReconciliationMaxDeltaMm: 4.0,
            ReconciliationGateMm: 25.0,
            SolverStatus: "CONVERGED",
            CompilationMethod: "parametric",
            EvidenceTags: ["fixture"],
            CompiledAtUtc: "2026-12-12T00:00:00Z",
            IrSha256: "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef");

        return new ArchitecturalMassingIR(
            ArchitecturalMassingIR.CurrentSchema,
            ArchitecturalMassingIR.RightHandedYUpMeters,
            "gltf-fixture",
            "glTF Test Fixture",
            "Multi-primitive multi-material",
            prov,
            new EnvelopeSummary(10.0, 8.0, 3.2, 6.2, 36.87, "hip", 1),
            [new(0, "Foundation", 0.0), new(1, "Level 1", 0.4), new(99, "Ridge", 6.2)],
            elements);
    }

    private static int ComponentByteSize(int compType) => compType switch
    {
        5120 or 5121 => 1,
        5122 or 5123 => 2,
        5125 or 5126 => 4,
        _ => 0,
    };

    private static int TypeComponents(string? type) => type switch
    {
        "SCALAR" => 1,
        "VEC2" => 2,
        "VEC3" => 3,
        "VEC4" => 4,
        "MAT2" => 4,
        "MAT3" => 9,
        "MAT4" => 16,
        _ => 0,
    };

    private static Vector3[] ReadVec3Accessor(JsonElement root, int accIdx, ReadOnlySpan<byte> bin)
    {
        var acc = root.GetProperty("accessors")[accIdx];
        int bvIdx = acc.GetProperty("bufferView").GetInt32();
        int count = acc.GetProperty("count").GetInt32();
        int accOff = acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
        var bv = root.GetProperty("bufferViews")[bvIdx];
        int bvOff = bv.TryGetProperty("byteOffset", out var bo) ? bo.GetInt32() : 0;
        int stride = bv.TryGetProperty("byteStride", out var bs) ? bs.GetInt32() : 12;

        var res = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            int o = bvOff + accOff + i * stride;
            float x = BinaryPrimitives.ReadSingleLittleEndian(bin.Slice(o, 4));
            float y = BinaryPrimitives.ReadSingleLittleEndian(bin.Slice(o + 4, 4));
            float z = BinaryPrimitives.ReadSingleLittleEndian(bin.Slice(o + 8, 4));
            res[i] = new Vector3(x, y, z);
        }
        return res;
    }

    private static int[] ReadScalarIndexAccessor(JsonElement root, int accIdx, ReadOnlySpan<byte> bin)
    {
        var acc = root.GetProperty("accessors")[accIdx];
        int bvIdx = acc.GetProperty("bufferView").GetInt32();
        int compType = acc.GetProperty("componentType").GetInt32();
        int count = acc.GetProperty("count").GetInt32();
        int accOff = acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
        var bv = root.GetProperty("bufferViews")[bvIdx];
        int bvOff = bv.TryGetProperty("byteOffset", out var bo) ? bo.GetInt32() : 0;
        int cSize = ComponentByteSize(compType);
        int stride = bv.TryGetProperty("byteStride", out var bs) ? bs.GetInt32() : cSize;

        var res = new int[count];
        for (int i = 0; i < count; i++)
        {
            int o = bvOff + accOff + i * stride;
            res[i] = compType switch
            {
                5121 => bin[o],
                5123 => BinaryPrimitives.ReadUInt16LittleEndian(bin.Slice(o, 2)),
                5125 => checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bin.Slice(o, 4))),
                _ => throw new InvalidDataException($"Unsupported index componentType {compType}"),
            };
        }
        return res;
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

        byte[] glb = [];
        uint c0Len = 0, c1Len = 0;
        int c1DataOff = 0;
        JsonDocument? doc = null;

        // Seed 1: glb_header_chunks
        try
        {
            var e1 = new List<string>();
            int sp = 0;
            glb = GltfExporter.ExportGlb(ir);
            if (glb.Length >= 28 && glb.Length % 4 == 0)
            {
                var span = glb.AsSpan();
                uint magic = BinaryPrimitives.ReadUInt32LittleEndian(span[..4]);
                uint ver = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4, 4));
                uint totalLen = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(8, 4));
                if (magic == GlbMagic && ver == 2 && totalLen == (uint)glb.Length) sp++;
                else e1.Add($"hdr magic=0x{magic:X8} ver={ver} totalLen={totalLen}/{glb.Length}");

                c0Len = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(12, 4));
                uint c0Type = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(16, 4));
                bool c0Ok = c0Type == ChunkJson && c0Len > 0 && c0Len % 4 == 0 && 20L + c0Len + 8 <= glb.Length;
                if (c0Ok) sp++;
                else e1.Add($"chunk0 type=0x{c0Type:X8} len={c0Len}");

                if (c0Ok)
                {
                    int c1Off = 20 + (int)c0Len;
                    c1Len = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(c1Off, 4));
                    uint c1Type = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(c1Off + 4, 4));
                    c1DataOff = c1Off + 8;
                    bool c1Ok = c1Type == ChunkBin && c1Len % 4 == 0 && glb.Length == 12 + 8 + (int)c0Len + 8 + (int)c1Len;
                    if (c1Ok) sp++;
                    else e1.Add($"chunk1 type=0x{c1Type:X8} len={c1Len} total={glb.Length}");
                }
            }
            else
            {
                e1.Add($"glb too short or unaligned (len={glb.Length})");
            }
            Record("glb_header_chunks", sp, 3, e1);
        }
        catch (Exception ex) { Record("glb_header_chunks", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

        try
        {
            if (glb.Length >= 20 + (int)c0Len && c0Len > 0)
            {
                string jsonStr = Encoding.UTF8.GetString(glb, 20, (int)c0Len).TrimEnd(' ', '\0');
                doc = JsonDocument.Parse(jsonStr);
            }

            // Seed 2: gltf_json_schema_provenance
            try
            {
                var e2 = new List<string>();
                int sp = 0;
                if (doc is null) { Record("gltf_json_schema_provenance", 0, 3, ["JSON chunk missing or unparseable"]); }
                else
                {
                var r = doc.RootElement;

                bool assetOk = r.TryGetProperty("asset", out var asset)
                    && asset.TryGetProperty("version", out var v) && v.GetString() == "2.0";
                bool extrasOk = assetOk && asset.TryGetProperty("extras", out var exProp)
                    && exProp.ValueKind == JsonValueKind.Object
                    && exProp.TryGetProperty("surveyId", out var sid) && sid.GetString() == ir.Provenance.SurveyId
                    && exProp.TryGetProperty("irSha256", out var sha) && sha.GetString() == ir.Provenance.IrSha256;
                if (assetOk && extrasOk) sp++;
                else e2.Add($"asset/extras invalid (assetOk={assetOk} extrasOk={extrasOk})");

                int sceneCnt = r.TryGetProperty("scenes", out var sc) && sc.ValueKind == JsonValueKind.Array ? sc.GetArrayLength() : 0;
                int nodeCnt = r.TryGetProperty("nodes", out var nd) && nd.ValueKind == JsonValueKind.Array ? nd.GetArrayLength() : 0;
                int meshCnt = r.TryGetProperty("meshes", out var ms) && ms.ValueKind == JsonValueKind.Array ? ms.GetArrayLength() : 0;
                if (sceneCnt >= 1 && nodeCnt >= 3 && meshCnt >= 3) sp++;
                else e2.Add($"counts scenes={sceneCnt}(>=1) nodes={nodeCnt}(>=3) meshes={meshCnt}(>=3)");

                int matCnt = r.TryGetProperty("materials", out var mats) && mats.ValueKind == JsonValueKind.Array ? mats.GetArrayLength() : 0;
                bool matsValid = matCnt >= 4;
                for (int i = 0; matsValid && i < matCnt; i++)
                {
                    if (!mats[i].TryGetProperty("pbrMetallicRoughness", out var pbr)
                        || !pbr.TryGetProperty("baseColorFactor", out var bcf)
                        || bcf.ValueKind != JsonValueKind.Array || bcf.GetArrayLength() != 4)
                    {
                        matsValid = false;
                    }
                }
                if (matsValid) sp++;
                else e2.Add($"materials={matCnt}(>=4) validPbr={matsValid}");

                Record("gltf_json_schema_provenance", sp, 3, e2);
                }
            }
            catch (Exception ex) { Record("gltf_json_schema_provenance", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

            // Seed 3: accessors_and_bufferviews
            try
            {
                var e3 = new List<string>();
                int sp = 0;
                if (doc is null) { Record("accessors_and_bufferviews", 0, 3, ["JSON chunk missing"]); }
                else
                {
                var r = doc.RootElement;

                var buffers = r.GetProperty("buffers");
                int bufLen = buffers.GetArrayLength() >= 1 ? buffers[0].GetProperty("byteLength").GetInt32() : -1;
                if (bufLen == (int)c1Len && bufLen > 0) sp++;
                else e3.Add($"buffers[0].byteLength={bufLen} != binChunkLen={c1Len}");

                var bvs = r.GetProperty("bufferViews");
                int badBv = 0;
                for (int i = 0; i < bvs.GetArrayLength(); i++)
                {
                    var bv = bvs[i];
                    int b = bv.GetProperty("buffer").GetInt32();
                    int off = bv.TryGetProperty("byteOffset", out var bo) ? bo.GetInt32() : 0;
                    int len = bv.GetProperty("byteLength").GetInt32();
                    if (b != 0 || off < 0 || len <= 0 || off + len > bufLen) badBv++;
                }
                if (bvs.GetArrayLength() > 0 && badBv == 0) sp++;
                else e3.Add($"bufferViews count={bvs.GetArrayLength()} bad={badBv}");

                var posAccIndices = new HashSet<int>();
                foreach (var m in r.GetProperty("meshes").EnumerateArray())
                {
                    foreach (var p in m.GetProperty("primitives").EnumerateArray())
                    {
                        if (p.GetProperty("attributes").TryGetProperty("POSITION", out var pa))
                            posAccIndices.Add(pa.GetInt32());
                    }
                }

                var accs = r.GetProperty("accessors");
                int badAcc = 0, badMinMax = 0;
                for (int i = 0; i < accs.GetArrayLength(); i++)
                {
                    var a = accs[i];
                    int bvIdx = a.GetProperty("bufferView").GetInt32();
                    int ct = a.GetProperty("componentType").GetInt32();
                    int cnt = a.GetProperty("count").GetInt32();
                    string? tp = a.GetProperty("type").GetString();
                    int cSize = ComponentByteSize(ct);
                    int comps = TypeComponents(tp);
                    int aOff = a.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
                    if (bvIdx < 0 || bvIdx >= bvs.GetArrayLength() || cSize == 0 || comps == 0 || cnt <= 0 || aOff < 0)
                    {
                        badAcc++;
                        continue;
                    }
                    int bvLen = bvs[bvIdx].GetProperty("byteLength").GetInt32();
                    int stride = bvs[bvIdx].TryGetProperty("byteStride", out var bs) ? bs.GetInt32() : cSize * comps;
                    if (aOff + (cnt - 1) * stride + cSize * comps > bvLen) badAcc++;

                    if (posAccIndices.Contains(i))
                    {
                        bool mmOk = a.TryGetProperty("min", out var mn) && mn.ValueKind == JsonValueKind.Array && mn.GetArrayLength() == 3
                            && a.TryGetProperty("max", out var mx) && mx.ValueKind == JsonValueKind.Array && mx.GetArrayLength() == 3;
                        if (!mmOk) badMinMax++;
                    }
                }
                if (accs.GetArrayLength() > 0 && badAcc == 0 && badMinMax == 0 && posAccIndices.Count > 0) sp++;
                else e3.Add($"accessors={accs.GetArrayLength()} badAcc={badAcc} badPosMinMax={badMinMax}");

                Record("accessors_and_bufferviews", sp, 3, e3);
                }
            }
            catch (Exception ex) { Record("accessors_and_bufferviews", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

            // Seed 4: geometry_roundtrip_parity
            try
            {
                var e4 = new List<string>();
                int sp = 0;
                if (doc is null || c1DataOff <= 0 || c1DataOff + (int)c1Len > glb.Length)
                {
                    Record("geometry_roundtrip_parity", 0, 3, ["missing JSON or BIN chunk"]);
                }
                else
                {
                var r = doc.RootElement;
                var bin = glb.AsSpan(c1DataOff, (int)c1Len);

                // Collect optional per-mesh translation from nodes (defaults to zero)
                var meshTranslations = new Dictionary<int, Vector3>();
                if (r.TryGetProperty("nodes", out var nodes))
                {
                    foreach (var n in nodes.EnumerateArray())
                    {
                        if (n.TryGetProperty("mesh", out var mi))
                        {
                            var tr = Vector3.Zero;
                            if (n.TryGetProperty("translation", out var t) && t.GetArrayLength() == 3)
                                tr = new Vector3((float)t[0].GetDouble(), (float)t[1].GetDouble(), (float)t[2].GetDouble());
                            meshTranslations[mi.GetInt32()] = tr;
                        }
                    }
                }

                int totalTris = 0, badFloats = 0, badNormals = 0, missingNormals = 0;
                var bMin = new Vector3(float.PositiveInfinity);
                var bMax = new Vector3(float.NegativeInfinity);

                var meshesEl = r.GetProperty("meshes");
                for (int mi = 0; mi < meshesEl.GetArrayLength(); mi++)
                {
                    var tr = meshTranslations.GetValueOrDefault(mi, Vector3.Zero);
                    foreach (var p in meshesEl[mi].GetProperty("primitives").EnumerateArray())
                    {
                        var attrs = p.GetProperty("attributes");
                        var pos = ReadVec3Accessor(r, attrs.GetProperty("POSITION").GetInt32(), bin);
                        if (!attrs.TryGetProperty("NORMAL", out var nAttr))
                        {
                            missingNormals++;
                        }
                        else
                        {
                            var norms = ReadVec3Accessor(r, nAttr.GetInt32(), bin);
                            if (norms.Length != pos.Length) badNormals++;
                            foreach (var nv in norms)
                            {
                                if (!float.IsFinite(nv.X) || !float.IsFinite(nv.Y) || !float.IsFinite(nv.Z)) badFloats++;
                                float len = nv.Length();
                                if (len < 0.95f || len > 1.05f) badNormals++;
                            }
                        }

                        foreach (var v0 in pos)
                        {
                            var v = v0 + tr;
                            if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z)) badFloats++;
                            bMin = Vector3.Min(bMin, v);
                            bMax = Vector3.Max(bMax, v);
                        }

                        if (p.TryGetProperty("indices", out var idxProp))
                        {
                            var idxs = ReadScalarIndexAccessor(r, idxProp.GetInt32(), bin);
                            if (idxs.Any(k => k < 0 || k >= pos.Length)) badFloats++;
                            totalTris += idxs.Length / 3;
                        }
                        else
                        {
                            totalTris += pos.Length / 3;
                        }
                    }
                }

                if (totalTris == expectedTris) sp++;
                else e4.Add($"triCount={totalTris} != expected={expectedTris}");

                if (badFloats == 0 && badNormals == 0 && missingNormals == 0) sp++;
                else e4.Add($"badFloats={badFloats} badNormals={badNormals} missingNormals={missingNormals}");

                bool boundsMatch = Vector3.Abs(bMin - expectedAudit.BoundsMin) is { X: <= 0.01f, Y: <= 0.01f, Z: <= 0.01f }
                    && Vector3.Abs(bMax - expectedAudit.BoundsMax) is { X: <= 0.01f, Y: <= 0.01f, Z: <= 0.01f };
                if (boundsMatch) sp++;
                else e4.Add($"bounds [{bMin}..{bMax}] != expected [{expectedAudit.BoundsMin}..{expectedAudit.BoundsMax}]");

                Record("geometry_roundtrip_parity", sp, 3, e4);
                }
            }
            catch (Exception ex) { Record("geometry_roundtrip_parity", 0, 3, [$"threw {ex.GetType().Name}: {ex.Message}"]); }

            // Seed 5: material_palette_fidelity
            try
            {
                var e5 = new List<string>();
                int sp = 0;
                if (doc is null) { Record("material_palette_fidelity", 0, 5, ["JSON chunk missing"]); }
                else
                {

                var colors = new List<(float R, float G, float B)>();
                foreach (var mat in doc.RootElement.GetProperty("materials").EnumerateArray())
                {
                    if (mat.TryGetProperty("pbrMetallicRoughness", out var pbr)
                        && pbr.TryGetProperty("baseColorFactor", out var bcf)
                        && bcf.GetArrayLength() >= 3)
                    {
                        colors.Add(((float)bcf[0].GetDouble(), (float)bcf[1].GetDouble(), (float)bcf[2].GetDouble()));
                    }
                }

                string[] expectedMats =
                [
                    MaterialClass.Stone,
                    MaterialClass.Timber,
                    MaterialClass.Glass,
                    MaterialClass.HearthMasonry,
                    MaterialClass.Shingle,
                ];
                foreach (string matName in expectedMats)
                {
                    var vis = MaterialPalette.Get(matName);
                    bool found = colors.Any(c =>
                        MathF.Abs(c.R - vis.R) <= 0.05f &&
                        MathF.Abs(c.G - vis.G) <= 0.05f &&
                        MathF.Abs(c.B - vis.B) <= 0.05f);
                    if (found) sp++;
                    else e5.Add($"missing palette RGB for {matName} ({vis.R:F2},{vis.G:F2},{vis.B:F2})");
                }
                Record("material_palette_fidelity", sp, expectedMats.Length, e5);
                }
            }
            catch (Exception ex) { Record("material_palette_fidelity", 0, 5, [$"threw {ex.GetType().Name}: {ex.Message}"]); }
        }
        finally
        {
            doc?.Dispose();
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
