using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArchTwin.Core;

public static class GltfExporter
{
    private const uint TargetArrayBuffer = 34962;
    private const uint TargetElementArrayBuffer = 34963;
    private const uint ComponentFloat = 5126;
    private const uint ComponentUInt32 = 5125;
    private const uint GlbMagic = 0x46546C67;
    private const uint JsonChunkMagic = 0x4E4F534A;
    private const uint BinChunkMagic = 0x004E4942;

    public static byte[] ExportGlb(ArchitecturalMassingIR ir)
    {
        ArgumentNullException.ThrowIfNull(ir);

        IReadOnlyList<ElementMesh> meshes = SolidMeshBuilder.TriangulateAll(ir) ?? Array.Empty<ElementMesh>();
        using MemoryStream bin = new();

        List<MaterialEntry> materialEntries = BuildMaterials(meshes);
        List<GroupEntry> groupEntries = BuildGroups(meshes, materialEntries);

        JsonArray nodes = new();
        JsonArray meshNodes = new();
        JsonArray accessors = new();
        JsonArray bufferViews = new();
        JsonArray sceneNodes = new();

        for (int i = 0; i < groupEntries.Count; i++)
        {
            GroupEntry group = groupEntries[i];
            int meshIndex = meshNodes.Count;
            int nodeIndex = nodes.Count;

            JsonObject mesh = new()
            {
                ["name"] = group.Name,
                ["primitives"] = new JsonArray(BuildPrimitive(group, bin, accessors, bufferViews))
            };

            meshNodes.Add(mesh);
            nodes.Add(new JsonObject
            {
                ["name"] = group.Name,
                ["mesh"] = meshIndex
            });
            sceneNodes.Add(nodeIndex);
        }

        byte[] binBytes = PadBinary(bin.ToArray());

        JsonObject gltf = new()
        {
            ["asset"] = BuildAsset(ir),
            ["scene"] = 0,
            ["scenes"] = new JsonArray(new JsonObject
            {
                ["name"] = ir.BuildingId,
                ["nodes"] = sceneNodes
            }),
            ["nodes"] = nodes,
            ["meshes"] = meshNodes,
            ["materials"] = new JsonArray(materialEntries.Select(static entry => (JsonNode)entry.Value).ToArray()),
            ["accessors"] = accessors,
            ["bufferViews"] = bufferViews,
            ["buffers"] = new JsonArray(new JsonObject
            {
                ["byteLength"] = binBytes.Length
            })
        };

        byte[] jsonBytes = PadJson(JsonSerializer.SerializeToUtf8Bytes(gltf, new JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never,
            WriteIndented = false
        }));

        return BuildGlb(jsonBytes, binBytes);
    }

    private static List<MaterialEntry> BuildMaterials(IReadOnlyList<ElementMesh> meshes)
    {
        List<MaterialEntry> result = new();
        foreach (string material in meshes.Select(static mesh => mesh.Material).Distinct(StringComparer.Ordinal).OrderBy(static value => value, StringComparer.Ordinal))
        {
            MaterialVisual visual = MaterialPalette.Get(material);
            bool isGlass = string.Equals(material, MaterialClass.Glass, StringComparison.Ordinal);

            JsonObject pbr = new()
            {
                ["baseColorFactor"] = new JsonArray(
                    JsonValue.Create(visual.R),
                    JsonValue.Create(visual.G),
                    JsonValue.Create(visual.B),
                    JsonValue.Create(isGlass ? 0.55f : 1.0f)),
                ["metallicFactor"] = JsonValue.Create(visual.Metallic),
                ["roughnessFactor"] = JsonValue.Create(visual.Roughness)
            };

            JsonObject materialJson = new()
            {
                ["name"] = material,
                ["pbrMetallicRoughness"] = pbr,
                ["doubleSided"] = false
            };

            if (isGlass)
            {
                materialJson["alphaMode"] = "BLEND";
            }

            result.Add(new MaterialEntry(material, materialJson));
        }

        return result;
    }

    private static List<GroupEntry> BuildGroups(IReadOnlyList<ElementMesh> meshes, IReadOnlyList<MaterialEntry> materialEntries)
    {
        Dictionary<string, int> materialIndex = new(StringComparer.Ordinal);
        for (int i = 0; i < materialEntries.Count; i++)
        {
            materialIndex[materialEntries[i].Name] = i;
        }

        List<GroupEntry> result = new();
        foreach (IGrouping<(string Role, string Material), ElementMesh> grouping in meshes
                     .GroupBy(static mesh => (mesh.Role, mesh.Material))
                     .OrderBy(static group => group.Key.Role, StringComparer.Ordinal)
                     .ThenBy(static group => group.Key.Material, StringComparer.Ordinal))
        {
            string name = $"{grouping.Key.Role}_{grouping.Key.Material}";
            if (!materialIndex.TryGetValue(grouping.Key.Material, out int material))
            {
                throw new InvalidOperationException($"Material '{grouping.Key.Material}' was not emitted.");
            }

            result.Add(new GroupEntry(name, grouping.ToList(), material));
        }

        return result;
    }

    private static JsonNode BuildAsset(ArchitecturalMassingIR ir)
    {
        ProvenanceReceipt receipt = ir.Provenance;
        JsonObject extras = new()
        {
            ["archive"] = receipt.Archive,
            ["surveyId"] = receipt.SurveyId,
            ["buildingId"] = receipt.BuildingId,
            ["sourceUrl"] = receipt.SourceUrl,
            ["license"] = receipt.License,
            ["reconciliationMaxDeltaMm"] = JsonValue.Create(receipt.ReconciliationMaxDeltaMm),
            ["irSha256"] = receipt.IrSha256
        };

        return new JsonObject
        {
            ["version"] = "2.0",
            ["generator"] = "ArchTwin .NET 10 Core",
            ["extras"] = extras
        };
    }

    private static JsonNode BuildPrimitive(GroupEntry group, MemoryStream bin, JsonArray accessors, JsonArray bufferViews)
    {
        List<Triangle> triangles = BuildTriangles(group.Meshes);
        int vertexCount = triangles.Count * 3;
        if (vertexCount == 0)
        {
            return new JsonObject();
        }

        float[] positions = new float[vertexCount * 3];
        float[] normals = new float[vertexCount * 3];
        uint[] indices = new uint[vertexCount];

        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float minZ = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        float maxZ = float.MinValue;

        int positionOffset = 0;
        int normalOffset = 0;
        int indexOffset = 0;

        for (int t = 0; t < triangles.Count; t++)
        {
            Triangle triangle = triangles[t];
            Vector3 normal = Vector3.Normalize(Vector3.Cross(triangle.B - triangle.A, triangle.C - triangle.A));
            if (normal.LengthSquared() < 0.000001f)
            {
                normal = Vector3.UnitY;
            }

            Vector3[] vertices =
            {
                triangle.A,
                triangle.B,
                triangle.C
            };

            for (int v = 0; v < 3; v++)
            {
                Vector3 vertex = vertices[v];
                positions[positionOffset++] = vertex.X;
                positions[positionOffset++] = vertex.Y;
                positions[positionOffset++] = vertex.Z;

                normals[normalOffset++] = normal.X;
                normals[normalOffset++] = normal.Y;
                normals[normalOffset++] = normal.Z;

                minX = Math.Min(minX, vertex.X);
                minY = Math.Min(minY, vertex.Y);
                minZ = Math.Min(minZ, vertex.Z);
                maxX = Math.Max(maxX, vertex.X);
                maxY = Math.Max(maxY, vertex.Y);
                maxZ = Math.Max(maxZ, vertex.Z);
            }

            indices[indexOffset++] = (uint)(t * 3);
            indices[indexOffset++] = (uint)(t * 3 + 1);
            indices[indexOffset++] = (uint)(t * 3 + 2);
        }

        int positionView = AddBufferView(bufferViews, bin, positions, TargetArrayBuffer);
        int normalView = AddBufferView(bufferViews, bin, normals, TargetArrayBuffer);
        int indexView = AddBufferView(bufferViews, bin, indices, TargetElementArrayBuffer);

        int positionAccessor = accessors.Count;
        accessors.Add(new JsonObject
        {
            ["bufferView"] = positionView,
            ["componentType"] = ComponentFloat,
            ["count"] = vertexCount,
            ["type"] = "VEC3",
            ["min"] = new JsonArray(JsonValue.Create(minX), JsonValue.Create(minY), JsonValue.Create(minZ)),
            ["max"] = new JsonArray(JsonValue.Create(maxX), JsonValue.Create(maxY), JsonValue.Create(maxZ))
        });

        int normalAccessor = accessors.Count;
        accessors.Add(new JsonObject
        {
            ["bufferView"] = normalView,
            ["componentType"] = ComponentFloat,
            ["count"] = vertexCount,
            ["type"] = "VEC3"
        });

        int indexAccessor = accessors.Count;
        accessors.Add(new JsonObject
        {
            ["bufferView"] = indexView,
            ["componentType"] = ComponentUInt32,
            ["count"] = (uint)indices.Length,
            ["type"] = "SCALAR"
        });

        return new JsonObject
        {
            ["attributes"] = new JsonObject
            {
                ["POSITION"] = positionAccessor,
                ["NORMAL"] = normalAccessor
            },
            ["indices"] = indexAccessor,
            ["material"] = group.MaterialIndex,
            ["mode"] = 4
        };
    }

    private static List<Triangle> BuildTriangles(IReadOnlyList<ElementMesh> meshes)
    {
        List<Triangle> result = new();
        foreach (ElementMesh mesh in meshes)
        {
            Vector3[] vertices = mesh.Vertices ?? Array.Empty<Vector3>();
            int[] indices = mesh.Indices ?? Array.Empty<int>();

            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                int ia = indices[i];
                int ib = indices[i + 1];
                int ic = indices[i + 2];
                if ((uint)ia >= (uint)vertices.Length || (uint)ib >= (uint)vertices.Length || (uint)ic >= (uint)vertices.Length)
                {
                    continue;
                }

                result.Add(new Triangle(vertices[ia], vertices[ib], vertices[ic]));
            }
        }

        return result;
    }

    private static int AddBufferView(JsonArray bufferViews, MemoryStream bin, Array data, uint target)
    {
        int offset = Align4((int)bin.Length);
        if (bin.Length != offset)
        {
            bin.Write(new byte[offset - bin.Length], 0, (int)(offset - bin.Length));
        }

        byte[] bytes = ToLittleEndianBytes(data);
        bin.Write(bytes, 0, bytes.Length);

        int view = bufferViews.Count;
        bufferViews.Add(new JsonObject
        {
            ["buffer"] = 0,
            ["byteOffset"] = offset,
            ["byteLength"] = bytes.Length,
            ["target"] = target
        });

        return view;
    }

    private static byte[] ToLittleEndianBytes(Array data)
    {
        int elementSize = data switch
        {
            float[] => 4,
            uint[] => 4,
            _ => throw new ArgumentException("Unsupported buffer data type.", nameof(data))
        };

        byte[] result = new byte[data.Length * elementSize];
        for (int i = 0; i < data.Length; i++)
        {
            int offset = i * elementSize;
            switch (data)
            {
                case float[] floats:
                    BinaryPrimitives.WriteSingleLittleEndian(result.AsSpan(offset, 4), floats[i]);
                    break;
                case uint[] uints:
                    BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, 4), uints[i]);
                    break;
            }
        }

        return result;
    }

    private static byte[] PadJson(byte[] jsonBytes)
    {
        int paddedLength = Align4(jsonBytes.Length);
        if (paddedLength == jsonBytes.Length)
        {
            return jsonBytes;
        }

        byte[] result = new byte[paddedLength];
        Buffer.BlockCopy(jsonBytes, 0, result, 0, jsonBytes.Length);
        for (int i = jsonBytes.Length; i < paddedLength; i++)
        {
            result[i] = 0x20;
        }

        return result;
    }

    private static byte[] PadBinary(byte[] binBytes)
    {
        int paddedLength = Align4(binBytes.Length);
        if (paddedLength == binBytes.Length)
        {
            return binBytes;
        }

        byte[] result = new byte[paddedLength];
        Buffer.BlockCopy(binBytes, 0, result, 0, binBytes.Length);
        return result;
    }

    private static byte[] BuildGlb(byte[] jsonBytes, byte[] binBytes)
    {
        int totalLength = 12 + 8 + jsonBytes.Length + 8 + binBytes.Length;
        byte[] result = new byte[totalLength];
        Span<byte> span = result.AsSpan();

        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0, 4), GlbMagic);
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(4, 4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(8, 4), (uint)totalLength);

        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(12, 4), (uint)jsonBytes.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(16, 4), JsonChunkMagic);
        jsonBytes.CopyTo(result, 20);

        int binHeader = 20 + jsonBytes.Length;
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(binHeader, 4), (uint)binBytes.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(binHeader + 4, 4), BinChunkMagic);
        binBytes.CopyTo(result, binHeader + 8);

        return result;
    }

    private static int Align4(int value)
    {
        return (value + 3) & ~3;
    }

    private sealed record MaterialEntry(string Name, JsonObject Value);

    private sealed record GroupEntry(string Name, IReadOnlyList<ElementMesh> Meshes, int MaterialIndex);

    private readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C);
}
