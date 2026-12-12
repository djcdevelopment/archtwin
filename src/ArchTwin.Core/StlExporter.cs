using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace ArchTwin.Core;

public static class StlExporter
{
    public static byte[] ExportBinaryStl(ArchitecturalMassingIR ir, double scaleDivisor = 100.0, bool zUpMillimeters = true)
    {
        ArgumentNullException.ThrowIfNull(ir);
        if (scaleDivisor <= 0.0 || double.IsNaN(scaleDivisor) || double.IsInfinity(scaleDivisor))
        {
            throw new ArgumentOutOfRangeException(nameof(scaleDivisor), "Scale divisor must be a positive finite value.");
        }

        IReadOnlyList<ElementMesh> meshes = SolidMeshBuilder.TriangulateAll(ir);
        int totalTris = meshes.Sum(m => m.Indices.Length / 3);

        byte[] buf = new byte[84 + totalTris * 50];
        WriteAsciiHeader(buf, ir, scaleDivisor, zUpMillimeters);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(80, 4), (uint)totalTris);

        float s = zUpMillimeters ? (float)(1000.0 / scaleDivisor) : (float)(1.0 / scaleDivisor);
        float minZ = zUpMillimeters ? FindMinZ(meshes, s) : 0.0f;
        int offset = 84;

        foreach (ElementMesh mesh in meshes)
        {
            Vector3[] vertices = mesh.Vertices;
            int[] indices = mesh.Indices;
            int triCount = indices.Length / 3;

            for (int t = 0; t < triCount; t++)
            {
                Vector3 v0 = Transform(vertices[indices[t * 3]], s, zUpMillimeters, minZ);
                Vector3 v1 = Transform(vertices[indices[t * 3 + 1]], s, zUpMillimeters, minZ);
                Vector3 v2 = Transform(vertices[indices[t * 3 + 2]], s, zUpMillimeters, minZ);

                Vector3 normal = Vector3.Cross(v1 - v0, v2 - v0);
                normal = normal.LengthSquared() > 1e-16f ? Vector3.Normalize(normal) : Vector3.UnitZ;

                Span<byte> span = buf.AsSpan(offset, 50);
                int f = 0;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), normal.X); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), normal.Y); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), normal.Z); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v0.X); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v0.Y); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v0.Z); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v1.X); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v1.Y); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v1.Z); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v2.X); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v2.Y); f += 4;
                BinaryPrimitives.WriteSingleLittleEndian(span.Slice(f, 4), v2.Z); f += 4;
                BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(f, 2), 0);

                offset += 50;
            }
        }

        return buf;
    }

    private static void WriteAsciiHeader(byte[] buf, ArchitecturalMassingIR ir, double scaleDivisor, bool zUpMillimeters)
    {
        string header = zUpMillimeters
            ? $"ArchTwin STL 1:{scaleDivisor:0.##} mm Z-up | {ir.Provenance.SurveyId} | Public Domain"
            : $"ArchTwin STL 1:{scaleDivisor:0.##} m Y-up | {ir.Provenance.SurveyId}";

        byte[] ascii = Encoding.ASCII.GetBytes(header);
        int copy = Math.Min(ascii.Length, 79);
        Array.Copy(ascii, 0, buf, 0, copy);
    }

    private static float FindMinZ(IReadOnlyList<ElementMesh> meshes, float s)
    {
        float minZ = float.MaxValue;
        bool found = false;

        foreach (ElementMesh mesh in meshes)
        {
            foreach (Vector3 vertex in mesh.Vertices)
            {
                float tz = vertex.Y * s;
                if (!found || tz < minZ)
                {
                    minZ = tz;
                    found = true;
                }
            }
        }

        return found ? minZ : 0.0f;
    }

    private static Vector3 Transform(Vector3 v, float s, bool zUpMillimeters, float minZ)
    {
        if (zUpMillimeters)
        {
            return new Vector3(v.X * s, -v.Z * s, v.Y * s - minZ);
        }

        return new Vector3(v.X * s, v.Y * s, v.Z * s);
    }
}
