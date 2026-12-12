using System.Security.Cryptography;
using System.Text;

namespace ArchTwin.Core;

public static class MassingCompiler
{
    public static ArchitecturalMassingIR Compile(MassingFootprintInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var elements = new List<MassElement>
        {
            MassElement.BoxBounds("stub-body", ElementRole.ExteriorWall, input.LowerWallMaterial, 1,
                0.0, input.WidthM, 0.0, input.EaveHeightM, 0.0, input.DepthM, "stub:body"),
        };
        RoofMassingBuilder.AppendRoofAndDormers(elements, input, input.EaveHeightM);
        AppendageMassingBuilder.AppendWingsAndPortico(elements, input, 0.0, input.EaveHeightM);

        double halfSpan = Math.Max(0.5, Math.Min(input.WidthM, input.DepthM) * 0.5);
        double pitchDeg = Math.Round(Math.Atan2(Math.Max(0.2, input.RidgeHeightM - input.EaveHeightM), halfSpan) * 180.0 / Math.PI, 2);
        int stories = input.EaveHeightM >= 4.2 ? 2 : 1;
        var levels = new List<FloorLevelMarker> { new(1, "Level 1", 0.0) };
        if (stories >= 2) levels.Add(new(2, "Level 2", Math.Round(input.EaveHeightM * 0.5, 2)));
        levels.Add(new(99, "Ridge", Math.Round(input.RidgeHeightM, 2)));

        var draft = new ArchitecturalMassingIR(
            ArchitecturalMassingIR.CurrentSchema,
            ArchitecturalMassingIR.RightHandedYUpMeters,
            input.BuildingId, input.Title, input.Subtitle,
            input.Provenance,
            new EnvelopeSummary(input.WidthM, input.DepthM, input.EaveHeightM, input.RidgeHeightM, pitchDeg, input.RoofForm, stories),
            levels, elements);
        string sha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(draft.ToJson()))).ToLowerInvariant();
        return draft with { Provenance = draft.Provenance with { IrSha256 = sha } };
    }
}
