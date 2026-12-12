using ArchTwin.Core;
using System.Globalization;
using System.Numerics;

namespace ArchTwin.Adapters.Valheim;

public static class ValheimBlueprintAdapter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string ExportBlueprint(ArchitecturalMassingIR ir)
    {
        ArgumentNullException.ThrowIfNull(ir);
        if (ir.Elements is null || ir.Elements.Count == 0)
            return "#Name:" + Sanitize(ir.BuildingId) + "\n#Creator:ArchTwin\n#Description:" + Sanitize(ir.Title) + " (" + ir.Provenance.SurveyId + ") — Optional Valheim Adapter\n#Category:ArchTwin\n#Pieces\n";

        var sb = new System.Text.StringBuilder();
        sb.Append("#Name:").Append(Sanitize(ir.BuildingId)).Append('\n');
        sb.Append("#Creator:ArchTwin\n");
        sb.Append("#Description:").Append(Sanitize(ir.Title)).Append(" (").Append(ir.Provenance.SurveyId).Append(") — Optional Valheim Adapter\n");
        sb.Append("#Category:ArchTwin\n");
        sb.Append("#Pieces\n");

        var sorted = ir.Elements.OrderBy(e => e.StoryIndex).ThenBy(e => e.Id).ToList();

        foreach (var el in sorted)
        {
            var mesh = SolidMeshBuilder.Triangulate(el);
            if (mesh is null || mesh.Vertices.Length == 0) continue;

            var v = mesh.Vertices;
            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;
            double minZ = double.MaxValue, maxZ = double.MinValue;
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i].X < minX) minX = v[i].X;
                if (v[i].X > maxX) maxX = v[i].X;
                if (v[i].Y < minY) minY = v[i].Y;
                if (v[i].Y > maxY) maxY = v[i].Y;
                if (v[i].Z < minZ) minZ = v[i].Z;
                if (v[i].Z > maxZ) maxZ = v[i].Z;
            }

            double spanX = Math.Max(0.04, maxX - minX);
            double spanY = Math.Max(0.04, maxY - minY);
            double spanZ = Math.Max(0.04, maxZ - minZ);
            double cx = (minX + maxX) * 0.5;
            double cy = (minY + maxY) * 0.5;
            double cz = (minZ + maxZ) * 0.5;

            string role = el.Role;
            string mat = el.Material;

            if (role == ElementRole.Foundation || role == ElementRole.FloorSlab || role == ElementRole.PorchDeck)
            {
                string prefab = FloorPrefab(mat);
                int cols = Math.Max(1, (int)Math.Ceiling(spanX / 2.0));
                int rows = Math.Max(1, (int)Math.Ceiling(spanZ / 2.0));
                for (int i = 0; i < cols; i++)
                    for (int j = 0; j < rows; j++)
                    {
                        double x = minX + i * 2.0 + 1.0;
                        double z = minZ + j * 2.0 + 1.0;
                        EmitPiece(sb, prefab, x, maxY, z, 0);
                    }
            }
            else if (role == ElementRole.ExteriorWall || role == ElementRole.InteriorWall || role == ElementRole.WingWall || role == ElementRole.GableEnd)
            {
                string prefab = WallPrefab(mat);
                double courseH = (mat == MaterialClass.Stone || mat == MaterialClass.Concrete || mat == MaterialClass.Brick) ? 1.0 : 2.0;
                int courses = Math.Max(1, (int)Math.Ceiling(spanY / courseH));
                if (spanX >= spanZ)
                {
                    int cols = Math.Max(1, (int)Math.Ceiling(spanX / 2.0));
                    for (int i = 0; i < cols; i++)
                        for (int c = 0; c < courses; c++)
                        {
                            double x = minX + i * 2.0 + 1.0;
                            double y = minY + c * courseH + courseH * 0.5;
                            EmitPiece(sb, prefab, x, y, cz, 0);
                        }
                }
                else
                {
                    int rows = Math.Max(1, (int)Math.Ceiling(spanZ / 2.0));
                    for (int j = 0; j < rows; j++)
                        for (int c = 0; c < courses; c++)
                        {
                            double z = minZ + j * 2.0 + 1.0;
                            double y = minY + c * courseH + courseH * 0.5;
                            EmitPiece(sb, prefab, cx, y, z, 90);
                        }
                }
            }
            else if (role == ElementRole.RoofSlope || role == ElementRole.WingRoof || role == ElementRole.PorticoRoof || role == ElementRole.Dormer)
            {
                string prefab = RoofPrefab(mat);
                int cols = Math.Max(1, (int)Math.Ceiling(spanX / 2.0));
                int rows = Math.Max(1, (int)Math.Ceiling(spanZ / 2.0));
                for (int i = 0; i < cols; i++)
                    for (int j = 0; j < rows; j++)
                    {
                        double x = minX + i * 2.0 + 1.0;
                        double z = minZ + j * 2.0 + 1.0;
                        EmitPiece(sb, prefab, x, cy, z, 0);
                    }
            }
            else if (role == ElementRole.Hearth)
            {
                EmitPiece(sb, "hearth", cx, minY, cz, 0);
            }
            else if (role == ElementRole.Chimney)
            {
                int courses = Math.Max(1, (int)Math.Ceiling(spanY / 1.0));
                for (int c = 0; c < courses; c++)
                {
                    double y = minY + c * 1.0 + 0.5;
                    EmitPiece(sb, "stone_wall_2x1", cx, y, cz, 0);
                }
            }
            else if (role == ElementRole.Stair)
            {
                string prefab = (mat == MaterialClass.Stone || mat == MaterialClass.Brick) ? "stone_stair" : "wood_stair";
                EmitPiece(sb, prefab, cx, cy, cz, 0);
            }
            else if (role == ElementRole.Column)
            {
                string prefab = (mat == MaterialClass.Stone || mat == MaterialClass.Brick) ? "stone_pillar" : "wood_pole2";
                int courses = Math.Max(1, (int)Math.Ceiling(spanY / 2.0));
                for (int c = 0; c < courses; c++)
                {
                    double y = minY + c * 2.0 + 1.0;
                    EmitPiece(sb, prefab, cx, y, cz, 0);
                }
            }
            else if (role == ElementRole.Beam)
            {
                int cols = Math.Max(1, (int)Math.Ceiling(spanX / 2.0));
                for (int i = 0; i < cols; i++)
                {
                    double x = minX + i * 2.0 + 1.0;
                    EmitPiece(sb, "wood_beam", x, cy, cz, 0);
                }
            }
            else if (role == ElementRole.OpeningFrame)
            {
                EmitPiece(sb, "wood_window", cx, cy, cz, 0);
            }
            else
            {
                EmitPiece(sb, "wood_floor", cx, cy, cz, 0);
            }
        }

        return sb.ToString();
    }

    private static string FloorPrefab(string mat) => mat switch
    {
        MaterialClass.Stone or MaterialClass.Concrete or MaterialClass.Brick => "stone_floor_2x2",
        _ => "wood_floor"
    };

    private static string WallPrefab(string mat) => mat switch
    {
        MaterialClass.Stone or MaterialClass.Concrete or MaterialClass.Brick => "stone_wall_2x1",
        MaterialClass.Log => "wood_wall_log",
        _ => "woodwall"
    };

    private static string RoofPrefab(string mat) => mat switch
    {
        MaterialClass.Slate or MaterialClass.Metal => "darkwood_roof",
        _ => "wood_roof"
    };

    private static void EmitPiece(System.Text.StringBuilder sb, string prefab, double x, double y, double z, double yawDeg)
    {
        if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y) || double.IsNaN(z) || double.IsInfinity(z))
            return;
        double yawRad = yawDeg * Math.PI / 180.0;
        float qx = 0f;
        float qy = (float)Math.Sin(yawRad * 0.5);
        float qz = 0f;
        float qw = (float)Math.Cos(yawRad * 0.5);
        double len = Math.Sqrt(qx * qx + qy * qy + qz * qz + qw * qw);
        if (len > 0) { qx /= (float)len; qy /= (float)len; qz /= (float)len; qw /= (float)len; }
        sb.Append(prefab).Append(";;");
        sb.Append(x.ToString("F4", Inv)).Append(';');
        sb.Append(y.ToString("F4", Inv)).Append(';');
        sb.Append(z.ToString("F4", Inv)).Append(';');
        sb.Append(qx.ToString("F5", Inv)).Append(';');
        sb.Append(qy.ToString("F5", Inv)).Append(';');
        sb.Append(qz.ToString("F5", Inv)).Append(';');
        sb.Append(qw.ToString("F5", Inv)).Append(";;\n");
    }

    private static string Sanitize(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "unnamed";
        var chars = s.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '\n' || chars[i] == '\r' || chars[i] == '\t')
                chars[i] = ' ';
        }
        return new string(chars);
    }
}
