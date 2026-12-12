using System.Globalization;
using System.Numerics;
using System.Text;

namespace ArchTwin.Core;

public sealed record ObjExportResult(string ObjText, string MtlText);

public static class ObjExporter
{
    public static ObjExportResult Export(ArchitecturalMassingIR ir, string mtlFileName = "model.mtl")
    {
        ArgumentNullException.ThrowIfNull(ir);
        ArgumentNullException.ThrowIfNull(mtlFileName);

        IReadOnlyList<ElementMesh> meshes = SolidMeshBuilder.TriangulateAll(ir);
        var inv = CultureInfo.InvariantCulture;

        // --- MTL ---
        var mtl = new StringBuilder(1024);
        mtl.Append("# ArchTwin Material Library | ").Append(ir.Provenance.SurveyId).Append(" | ").Append(ir.Provenance.License).Append('\n');

        var mats = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var m in meshes) mats.Add(m.Material);

        foreach (var mat in mats)
        {
            var v = MaterialPalette.Get(mat);
            mtl.Append("newmtl ").Append(mat).Append('\n');
            mtl.Append("Ka 0.1000 0.1000 0.1000\n");
            mtl.Append("Kd ").Append(v.R.ToString("F4", inv)).Append(' ')
                .Append(v.G.ToString("F4", inv)).Append(' ')
                .Append(v.B.ToString("F4", inv)).Append('\n');
            mtl.Append("Ks 0.1200 0.1200 0.1200\n");
            mtl.Append("Ns ").Append((1.0f - v.Roughness).ToString("F4", inv)).Append('\n');
            mtl.Append("d ").Append((mat == "glass" ? 0.55 : 1.0).ToString("F4", inv)).Append('\n');
        }

        // --- OBJ ---
        var obj = new StringBuilder(4096);
        obj.Append("# ArchTwin OBJ (Right-Handed Y-Up Meters) | ").Append(ir.Provenance.SurveyId).Append(" | SHA256:").Append(ir.Provenance.IrSha256).Append('\n');
        obj.Append("mtllib ").Append(mtlFileName).Append('\n');
        obj.Append("o ").Append(Sanitize(ir.Provenance.BuildingId)).Append('\n');

        var groups = new SortedDictionary<(string, string), List<ElementMesh>>(
            Comparer<(string, string)>.Create((a, b) =>
            {
                int c = string.CompareOrdinal(a.Item1, b.Item1);
                return c != 0 ? c : string.CompareOrdinal(a.Item2, b.Item2);
            }));

        foreach (var m in meshes)
        {
            var key = (m.Role, m.Material);
            if (!groups.TryGetValue(key, out var list))
                groups[key] = list = new List<ElementMesh>();
            list.Add(m);
        }

        int gv = 0, gvn = 0;
        foreach (var (role, mat) in groups.Keys)
        {
            obj.Append("g ").Append(role).Append('_').Append(mat).Append('\n');
            obj.Append("usemtl ").Append(mat).Append('\n');
            foreach (var mesh in groups[(role, mat)])
            {
                var verts = mesh.Vertices;
                var idx = mesh.Indices;
                for (int i = 0; i < idx.Length; i += 3)
                {
                    Vector3 a = verts[idx[i]], b = verts[idx[i + 1]], c = verts[idx[i + 2]];
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    float len = n.Length();
                    if (len < 1e-9f) n = Vector3.UnitY;
                    else n /= len;

                    gv += 3;
                    int v1 = gv - 2, v2 = gv - 1, v3 = gv;
                    gvn++;

                    obj.Append("v ").Append(a.X.ToString("F4", inv)).Append(' ')
                        .Append(a.Y.ToString("F4", inv)).Append(' ')
                        .Append(a.Z.ToString("F4", inv)).Append('\n');
                    obj.Append("v ").Append(b.X.ToString("F4", inv)).Append(' ')
                        .Append(b.Y.ToString("F4", inv)).Append(' ')
                        .Append(b.Z.ToString("F4", inv)).Append('\n');
                    obj.Append("v ").Append(c.X.ToString("F4", inv)).Append(' ')
                        .Append(c.Y.ToString("F4", inv)).Append(' ')
                        .Append(c.Z.ToString("F4", inv)).Append('\n');
                    obj.Append("vn ").Append(n.X.ToString("F5", inv)).Append(' ')
                        .Append(n.Y.ToString("F5", inv)).Append(' ')
                        .Append(n.Z.ToString("F5", inv)).Append('\n');
                    obj.Append("f ").Append(v1).Append("//").Append(gvn)
                        .Append(' ').Append(v2).Append("//").Append(gvn)
                        .Append(' ').Append(v3).Append("//").Append(gvn).Append('\n');
                }
            }
        }

        return new ObjExportResult(obj.ToString(), mtl.ToString());
    }

    private static string Sanitize(string id)
    {
        if (string.IsNullOrEmpty(id)) return "model";
        var sb = new StringBuilder(id.Length);
        foreach (char ch in id)
            sb.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_');
        return sb.ToString();
    }
}
