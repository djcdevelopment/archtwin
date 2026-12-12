using System.Numerics;

namespace ArchTwin.Core;

public sealed record ElementMesh(
    string ElementId,
    string Role,
    string Material,
    int StoryIndex,
    Vector3[] Vertices,
    int[] Indices);

public sealed record MeshAuditResult(
    bool IsWatertight,
    int SolidCount,
    int TriangleCount,
    int BoundaryEdgeCount,
    int NonManifoldEdgeCount,
    int DegenerateTriangleCount,
    int NegativeVolumeSolids,
    double TotalVolumeM3,
    Vector3 BoundsMin,
    Vector3 BoundsMax,
    string Summary);

/// <summary>
/// Deterministic watertight triangulation for every closed MassElement primitive in right-handed Y-up meters.
/// Guarantees outward CCW triangle winding (positive signed volume) and paired opposite half-edges per solid.
/// </summary>
public static class SolidMeshBuilder
{
    public static ElementMesh Triangulate(MassElement el)
    {
        ArgumentNullException.ThrowIfNull(el);
        return el.PrimitiveKind switch
        {
            "box" => BuildBox(el),
            "extruded_poly" => BuildExtrudedPoly(el),
            "frustum" => BuildFrustum(el),
            "cylinder" => BuildCylinder(el),
            "dome" => BuildDome(el),
            _ => throw new ArgumentException($"Unsupported PrimitiveKind '{el.PrimitiveKind}' on element '{el.Id}'."),
        };
    }

    public static IReadOnlyList<ElementMesh> TriangulateAll(ArchitecturalMassingIR ir)
    {
        ArgumentNullException.ThrowIfNull(ir);
        var list = new List<ElementMesh>(ir.Elements.Count);
        foreach (var el in ir.Elements)
            list.Add(Triangulate(el));
        return list;
    }

    private static ElementMesh BuildBox(MassElement el)
    {
        if (el.Center is null || el.Center.Length != 3 || el.Size is null || el.Size.Length != 3)
            throw new ArgumentException($"Box '{el.Id}' requires Center[3] and Size[3].");
        float hx = (float)(Math.Abs(el.Size[0]) * 0.5);
        float hy = (float)(Math.Abs(el.Size[1]) * 0.5);
        float hz = (float)(Math.Abs(el.Size[2]) * 0.5);
        if (hx < 1e-4f || hy < 1e-4f || hz < 1e-4f)
            throw new ArgumentException($"Box '{el.Id}' has degenerate size.");

        float cx = (float)el.Center[0], cy = (float)el.Center[1], cz = (float)el.Center[2];
        float rad = (float)(el.YawDeg * Math.PI / 180.0);
        float cos = MathF.Cos(rad), sin = MathF.Sin(rad);

        Vector3 Tf(float x, float y, float z) =>
            new(cx + x * cos + z * sin, cy + y, cz - x * sin + z * cos);

        // 8 corners: 0..3 bottom (y=-hy), 4..7 top (y=+hy)
        var v = new Vector3[]
        {
            Tf(-hx, -hy, -hz), // 0: -X, -Y, -Z
            Tf(+hx, -hy, -hz), // 1: +X, -Y, -Z
            Tf(+hx, -hy, +hz), // 2: +X, -Y, +Z
            Tf(-hx, -hy, +hz), // 3: -X, -Y, +Z
            Tf(-hx, +hy, -hz), // 4: -X, +Y, -Z
            Tf(+hx, +hy, -hz), // 5: +X, +Y, -Z
            Tf(+hx, +hy, +hz), // 6: +X, +Y, +Z
            Tf(-hx, +hy, +hz), // 7: -X, +Y, +Z
        };

        // Right-handed outward CCW faces
        int[] idx =
        [
            // Bottom (-Y): looking from -Y, 0->1->2->3 is CCW
            0, 1, 2,  0, 2, 3,
            // Top (+Y): looking from +Y, 4->7->6->5 is CCW
            4, 7, 6,  4, 6, 5,
            // Front (+Z): 3->2->6->7 is CCW
            3, 2, 6,  3, 6, 7,
            // Back (-Z): 1->0->4->5 is CCW
            1, 0, 4,  1, 4, 5,
            // Right (+X): 2->1->5->6 is CCW
            2, 1, 5,  2, 5, 6,
            // Left (-X): 0->3->7->4 is CCW
            0, 3, 7,  0, 7, 4,
        ];
        EnsureOutwardWinding(v, idx);
        return new ElementMesh(el.Id, el.Role, el.Material, el.StoryIndex, v, idx);
    }

    private static ElementMesh BuildExtrudedPoly(MassElement el)
    {
        if (el.Profile2D is null || el.Profile2D.Length < 3)
            throw new ArgumentException($"ExtrudedPoly '{el.Id}' requires >= 3 profile points.");
        double eMin = Math.Min(el.ExtrudeMin, el.ExtrudeMax);
        double eMax = Math.Max(el.ExtrudeMin, el.ExtrudeMax);
        if (eMax - eMin < 1e-4)
            throw new ArgumentException($"ExtrudedPoly '{el.Id}' has zero extrusion depth.");

        var pts = el.Profile2D.Select(p => (U: p[0], V: p[1])).ToList();
        double area2 = 0.0;
        for (int i = 0; i < pts.Count; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % pts.Count];
            area2 += a.U * b.V - b.U * a.V;
        }
        if (Math.Abs(area2) < 1e-6)
            throw new ArgumentException($"ExtrudedPoly '{el.Id}' has degenerate 2D profile.");
        if (area2 < 0.0) pts.Reverse();

        string axis = (el.ExtrudeAxis ?? "x").ToLowerInvariant();
        Vector3 MapPoint(double u, double v, double w) => axis switch
        {
            "x" => new((float)w, (float)v, (float)u),
            "y" => new((float)u, (float)w, (float)v),
            "z" => new((float)u, (float)v, (float)w),
            _ => throw new ArgumentException($"Invalid ExtrudeAxis '{axis}' on '{el.Id}'."),
        };

        int n = pts.Count;
        var verts = new Vector3[n * 2];
        for (int i = 0; i < n; i++)
        {
            verts[i] = MapPoint(pts[i].U, pts[i].V, eMin);
            verts[n + i] = MapPoint(pts[i].U, pts[i].V, eMax);
        }

        // Ear-clipping triangulation for simple polygon caps (handles both convex and concave e.g. gambrel/L-profiles)
        var capTris = TriangulateSimplePolygon2D(pts);
        var idx = new List<int>(capTris.Count * 2 + n * 6);

        // Min cap (reversed)
        for (int i = 0; i < capTris.Count; i += 3)
        {
            idx.Add(capTris[i]);
            idx.Add(capTris[i + 2]);
            idx.Add(capTris[i + 1]);
        }
        // Max cap
        for (int i = 0; i < capTris.Count; i += 3)
        {
            idx.Add(n + capTris[i]);
            idx.Add(n + capTris[i + 1]);
            idx.Add(n + capTris[i + 2]);
        }
        // Side quads
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            idx.Add(i); idx.Add(j); idx.Add(n + j);
            idx.Add(i); idx.Add(n + j); idx.Add(n + i);
        }

        var idxArr = idx.ToArray();
        EnsureOutwardWinding(verts, idxArr);
        return new ElementMesh(el.Id, el.Role, el.Material, el.StoryIndex, verts, idxArr);
    }

    private static ElementMesh BuildFrustum(MassElement el)
    {
        if (el.TopY <= el.BaseY + 1e-4)
            throw new ArgumentException($"Frustum '{el.Id}' requires TopY > BaseY.");
        double bMinX = Math.Min(el.BaseMinX, el.BaseMaxX), bMaxX = Math.Max(el.BaseMinX, el.BaseMaxX);
        double bMinZ = Math.Min(el.BaseMinZ, el.BaseMaxZ), bMaxZ = Math.Max(el.BaseMinZ, el.BaseMaxZ);
        double tMinX = Math.Min(el.TopMinX, el.TopMaxX), tMaxX = Math.Max(el.TopMinX, el.TopMaxX);
        double tMinZ = Math.Min(el.TopMinZ, el.TopMaxZ), tMaxZ = Math.Max(el.TopMinZ, el.TopMaxZ);

        // Enforce minimal non-degenerate ridge cap width so every top face is strictly manifold
        if (tMaxX - tMinX < 0.04) { double mid = (tMinX + tMaxX) * 0.5; tMinX = mid - 0.02; tMaxX = mid + 0.02; }
        if (tMaxZ - tMinZ < 0.04) { double mid = (tMinZ + tMaxZ) * 0.5; tMinZ = mid - 0.02; tMaxZ = mid + 0.02; }

        var v = new Vector3[]
        {
            new((float)bMinX, (float)el.BaseY, (float)bMinZ),
            new((float)bMaxX, (float)el.BaseY, (float)bMinZ),
            new((float)bMaxX, (float)el.BaseY, (float)bMaxZ),
            new((float)bMinX, (float)el.BaseY, (float)bMaxZ),
            new((float)tMinX, (float)el.TopY,  (float)tMinZ),
            new((float)tMaxX, (float)el.TopY,  (float)tMinZ),
            new((float)tMaxX, (float)el.TopY,  (float)tMaxZ),
            new((float)tMinX, (float)el.TopY,  (float)tMaxZ),
        };
        int[] idx =
        [
            0, 1, 2,  0, 2, 3,
            4, 7, 6,  4, 6, 5,
            3, 2, 6,  3, 6, 7,
            1, 0, 4,  1, 4, 5,
            2, 1, 5,  2, 5, 6,
            0, 3, 7,  0, 7, 4,
        ];
        EnsureOutwardWinding(v, idx);
        return new ElementMesh(el.Id, el.Role, el.Material, el.StoryIndex, v, idx);
    }

    private static ElementMesh BuildCylinder(MassElement el)
    {
        if (el.Center is null || el.Center.Length != 3)
            throw new ArgumentException($"Cylinder '{el.Id}' requires Center[3].");
        int sides = Math.Clamp(el.Sides > 0 ? el.Sides : 12, 4, 32);
        double rb = Math.Max(0.04, el.RadiusBottom);
        double rt = Math.Max(0.04, el.RadiusTop);
        double h = Math.Max(0.04, el.Height);
        double cx = el.Center[0], by = el.Center[1], cz = el.Center[2];
        double yaw = el.YawDeg * Math.PI / 180.0;

        // Vertices: 0..sides-1 bottom ring, sides..2*sides-1 top ring, 2*sides bottom center, 2*sides+1 top center
        var verts = new Vector3[sides * 2 + 2];
        for (int i = 0; i < sides; i++)
        {
            double a = yaw + (2.0 * Math.PI * i / sides);
            double ca = Math.Cos(a), sa = Math.Sin(a);
            verts[i] = new((float)(cx + rb * ca), (float)by, (float)(cz + rb * sa));
            verts[sides + i] = new((float)(cx + rt * ca), (float)(by + h), (float)(cz + rt * sa));
        }
        int botC = sides * 2;
        int topC = sides * 2 + 1;
        verts[botC] = new((float)cx, (float)by, (float)cz);
        verts[topC] = new((float)cx, (float)(by + h), (float)cz);

        var idx = new List<int>(sides * 12);
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            // Side quad
            idx.Add(i); idx.Add(sides + i); idx.Add(sides + j);
            idx.Add(i); idx.Add(sides + j); idx.Add(j);
            // Bottom cap
            idx.Add(botC); idx.Add(i); idx.Add(j);
            // Top cap
            idx.Add(topC); idx.Add(sides + j); idx.Add(sides + i);
        }
        var idxArr = idx.ToArray();
        EnsureOutwardWinding(verts, idxArr);
        return new ElementMesh(el.Id, el.Role, el.Material, el.StoryIndex, verts, idxArr);
    }

    private static ElementMesh BuildDome(MassElement el)
    {
        if (el.Center is null || el.Center.Length != 3)
            throw new ArgumentException($"Dome '{el.Id}' requires Center[3].");
        int sides = Math.Clamp(el.Sides > 0 ? el.Sides : 16, 6, 32);
        int rings = Math.Clamp(el.Rings > 0 ? el.Rings : 6, 3, 12);
        double r = Math.Max(0.08, el.RadiusBottom);
        double h = Math.Max(0.08, el.Height);
        double cx = el.Center[0], by = el.Center[1], cz = el.Center[2];

        // Rings 0..rings-1 (latitude phi from 0 to < pi/2), plus bottom center & top apex
        var verts = new List<Vector3>(rings * sides + 2);
        for (int ri = 0; ri < rings; ri++)
        {
            double phi = (Math.PI * 0.5) * ri / rings;
            double rr = Math.Max(0.03, r * Math.Cos(phi));
            double yy = by + h * Math.Sin(phi);
            for (int si = 0; si < sides; si++)
            {
                double a = 2.0 * Math.PI * si / sides;
                verts.Add(new((float)(cx + rr * Math.Cos(a)), (float)yy, (float)(cz + rr * Math.Sin(a))));
            }
        }
        int botC = verts.Count;
        verts.Add(new((float)cx, (float)by, (float)cz));
        int apex = verts.Count;
        verts.Add(new((float)cx, (float)(by + h), (float)cz));

        var idx = new List<int>(rings * sides * 6 + sides * 6);
        // Bottom cap
        for (int si = 0; si < sides; si++)
        {
            int sj = (si + 1) % sides;
            idx.Add(botC); idx.Add(si); idx.Add(sj);
        }
        // Latitude bands
        for (int ri = 0; ri < rings - 1; ri++)
        {
            int rowA = ri * sides;
            int rowB = (ri + 1) * sides;
            for (int si = 0; si < sides; si++)
            {
                int sj = (si + 1) % sides;
                idx.Add(rowA + si); idx.Add(rowB + si); idx.Add(rowB + sj);
                idx.Add(rowA + si); idx.Add(rowB + sj); idx.Add(rowA + sj);
            }
        }
        // Top apex fan
        int topRow = (rings - 1) * sides;
        for (int si = 0; si < sides; si++)
        {
            int sj = (si + 1) % sides;
            idx.Add(topRow + si); idx.Add(apex); idx.Add(topRow + sj);
        }

        var vArr = verts.ToArray();
        var idxArr = idx.ToArray();
        EnsureOutwardWinding(vArr, idxArr);
        return new ElementMesh(el.Id, el.Role, el.Material, el.StoryIndex, vArr, idxArr);
    }

    private static List<int> TriangulateSimplePolygon2D(List<(double U, double V)> pts)
    {
        var tris = new List<int>();
        var rem = Enumerable.Range(0, pts.Count).ToList();
        int guard = pts.Count * pts.Count + 10;
        while (rem.Count > 3 && guard-- > 0)
        {
            bool clipped = false;
            for (int i = 0; i < rem.Count; i++)
            {
                int iPrev = rem[(i + rem.Count - 1) % rem.Count];
                int iCurr = rem[i];
                int iNext = rem[(i + 1) % rem.Count];
                var a = pts[iPrev]; var b = pts[iCurr]; var c = pts[iNext];
                if (Cross2D(a, b, c) <= 1e-9) continue;

                bool inside = false;
                for (int j = 0; j < rem.Count; j++)
                {
                    int idx = rem[j];
                    if (idx == iPrev || idx == iCurr || idx == iNext) continue;
                    if (PointInTri2D(pts[idx], a, b, c)) { inside = true; break; }
                }
                if (inside) continue;

                tris.Add(iPrev); tris.Add(iCurr); tris.Add(iNext);
                rem.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped) break;
        }
        if (rem.Count == 3)
        {
            tris.Add(rem[0]); tris.Add(rem[1]); tris.Add(rem[2]);
        }
        return tris;
    }

    private static double Cross2D((double U, double V) a, (double U, double V) b, (double U, double V) c) =>
        (b.U - a.U) * (c.V - a.V) - (b.V - a.V) * (c.U - a.U);

    private static bool PointInTri2D((double U, double V) p, (double U, double V) a, (double U, double V) b, (double U, double V) c)
    {
        double c1 = Cross2D(a, b, p), c2 = Cross2D(b, c, p), c3 = Cross2D(c, a, p);
        return c1 >= -1e-9 && c2 >= -1e-9 && c3 >= -1e-9;
    }

    public static double SignedVolume(Vector3[] verts, int[] indices)
    {
        double vol6 = 0.0;
        for (int i = 0; i < indices.Length; i += 3)
        {
            var a = verts[indices[i]];
            var b = verts[indices[i + 1]];
            var c = verts[indices[i + 2]];
            vol6 += Vector3.Dot(a, Vector3.Cross(b, c));
        }
        return vol6 / 6.0;
    }

    private static void EnsureOutwardWinding(Vector3[] verts, int[] indices)
    {
        if (SignedVolume(verts, indices) < 0.0)
        {
            for (int i = 0; i < indices.Length; i += 3)
                (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
        }
    }

    public static MeshAuditResult AuditWatertight(IReadOnlyList<ElementMesh> meshes)
    {
        int totalTris = 0, boundaryEdges = 0, nonManifoldEdges = 0, degenTris = 0, negVol = 0;
        double totalVol = 0.0;
        var bMin = new Vector3(float.PositiveInfinity);
        var bMax = new Vector3(float.NegativeInfinity);

        foreach (var m in meshes)
        {
            var dirEdges = new Dictionary<(int, int), int>();
            foreach (var v in m.Vertices)
            {
                if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z))
                    degenTris++;
                bMin = Vector3.Min(bMin, v);
                bMax = Vector3.Max(bMax, v);
            }

            double vol = SignedVolume(m.Vertices, m.Indices);
            if (vol <= 1e-7) negVol++;
            totalVol += Math.Max(0.0, vol);

            for (int i = 0; i < m.Indices.Length; i += 3)
            {
                totalTris++;
                int i0 = m.Indices[i], i1 = m.Indices[i + 1], i2 = m.Indices[i + 2];
                var cross = Vector3.Cross(m.Vertices[i1] - m.Vertices[i0], m.Vertices[i2] - m.Vertices[i0]);
                if (cross.LengthSquared() < 1e-12f) degenTris++;

                foreach (var e in new[] { (i0, i1), (i1, i2), (i2, i0) })
                {
                    dirEdges.TryGetValue(e, out int c);
                    dirEdges[e] = c + 1;
                }
            }

            foreach (var kv in dirEdges)
            {
                if (kv.Value != 1) nonManifoldEdges++;
                if (!dirEdges.TryGetValue((kv.Key.Item2, kv.Key.Item1), out int opp) || opp != 1)
                    boundaryEdges++;
            }
        }

        if (meshes.Count == 0) { bMin = Vector3.Zero; bMax = Vector3.Zero; }
        bool ok = meshes.Count > 0 && boundaryEdges == 0 && nonManifoldEdges == 0 && degenTris == 0 && negVol == 0;
        string summary = ok
            ? $"WATERTIGHT(solids={meshes.Count}, tris={totalTris}, vol={totalVol:F2}m3)"
            : $"LEAKY(solids={meshes.Count}, boundary={boundaryEdges}, nonManifold={nonManifoldEdges}, degen={degenTris}, negVol={negVol})";
        return new MeshAuditResult(ok, meshes.Count, totalTris, boundaryEdges, nonManifoldEdges, degenTris, negVol, totalVol, bMin, bMax, summary);
    }
}
