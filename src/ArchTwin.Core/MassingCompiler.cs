using System.Security.Cryptography;
using System.Text;

namespace ArchTwin.Core;

public static class MassingCompiler
{
    public static ArchitecturalMassingIR Compile(MassingFootprintInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        double w = input.WidthM;
        double d = input.DepthM;
        double wallT = 0.28;
        double baseY = input.HasFoundationPlinth ? 0.45 : 0.20;
        double wallTopY = Math.Max(baseY + 2.2, input.EaveHeightM);
        double storySpan = wallTopY - baseY;
        int stories = storySpan >= 3.8 ? 2 : 1;
        double level2Y = stories >= 2 ? Math.Round(baseY + storySpan * 0.5, 3) : wallTopY;

        var elements = new List<MassElement>();

        string prov = string.IsNullOrWhiteSpace(input.Provenance.SurveyId) ? input.BuildingId : input.Provenance.SurveyId;

        // 2. Foundation & Ground Slab
        if (input.HasFoundationPlinth)
        {
            elements.Add(MassElement.BoxBounds(
                "foundation-plinth", ElementRole.Foundation, MaterialClass.Stone, 0,
                0.0, w, 0.0, baseY - 0.16, 0.0, d, $"{prov}:foundation"));
        }
        elements.Add(MassElement.BoxBounds(
            "ground-slab", ElementRole.FloorSlab, MaterialClass.Timber, 1,
            0.0, w, Math.Max(0.0, baseY - 0.16), baseY, 0.0, d, $"{prov}:floor-l1"));

        // 3. Exterior Walls with pierced openings
        BuildExteriorWalls(elements, input, w, d, wallT, baseY, wallTopY, level2Y, stories);

        // 4. Interior architecture
        if (input.IncludeInterior)
        {
            BuildInterior(elements, input, w, d, wallT, baseY, wallTopY, level2Y, stories);
        }

        // 5. Roof & Appendages
        RoofMassingBuilder.AppendRoofAndDormers(elements, input, wallTopY);
        AppendageMassingBuilder.AppendWingsAndPortico(elements, input, baseY, wallTopY);

        // 6. Envelope, FloorLevels, SHA256
        var levels = new List<FloorLevelMarker>
        {
            new(1, "Level 1", Math.Round(baseY, 3)),
        };
        if (stories >= 2)
            levels.Add(new(2, "Level 2", Math.Round(level2Y, 3)));
        levels.Add(new(3, "Eave", Math.Round(wallTopY, 3)));
        levels.Add(new(99, "Ridge", Math.Round(input.RidgeHeightM, 3)));

        double roofPitchDeg = Math.Round(
            Math.Atan2(Math.Max(0.2, input.RidgeHeightM - wallTopY), Math.Min(w, d) * 0.5) * 180.0 / Math.PI, 2);

        var draft = new ArchitecturalMassingIR(
            ArchitecturalMassingIR.CurrentSchema,
            ArchitecturalMassingIR.RightHandedYUpMeters,
            input.BuildingId, input.Title, input.Subtitle,
            input.Provenance,
            new EnvelopeSummary(w, d, input.EaveHeightM, input.RidgeHeightM, roofPitchDeg, input.RoofForm, stories),
            levels, elements);

        string sha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(draft.ToJson()))).ToLowerInvariant();
        return draft with { Provenance = draft.Provenance with { IrSha256 = sha } };
    }

    private static void BuildExteriorWalls(
        List<MassElement> elements,
        MassingFootprintInput input,
        double w, double d, double wallT,
        double baseY, double wallTopY, double level2Y, int stories)
    {
        // Wall faces: (side, minU, maxU, minV, maxV, minN, maxN, axisU, axisV, axisN)
        // For south/north: U = X, V = Y, N = Z
        // For west/east:   U = Z, V = Y, N = X
        var faces = new (string side, double minU, double maxU, double minN, double maxN, bool uIsX)[]
        {
            ("south", 0.0, w, d - wallT, d, true),
            ("north", 0.0, w, 0.0, wallT, true),
            ("west",  0.0, d, 0.0, wallT, false),
            ("east",  0.0, d, w - wallT, w, false),
        };

        for (int s = 1; s <= stories; s++)
        {
            double storyBotY = s == 1 ? baseY : level2Y;
            double storyTopY = s == 1 ? (stories >= 2 ? level2Y : wallTopY) : wallTopY;
            string material = s == 1 ? input.LowerWallMaterial : input.UpperWallMaterial;

            foreach (var face in faces)
            {
                double span = face.maxU - face.minU;
                if (span < 0.5) continue;

                // Filter openings for this face and story
                var openings = new List<WallOpeningInput>();
                foreach (var op in input.Openings)
                {
                    if (!string.Equals(op.WallSide, face.side, StringComparison.OrdinalIgnoreCase)) continue;
                    // Story 2: only windows (exclude doors)
                    bool isDoor = string.Equals(op.Kind, "door", StringComparison.OrdinalIgnoreCase);
                    if (s == 2 && isDoor) continue;
                    // Clamp centerU safely inside wall
                    double halfW = op.WidthM * 0.5;
                    double lo = face.minU + wallT + halfW + 0.10;
                    double hi = face.maxU - wallT - halfW - 0.10;
                    if (hi <= lo) continue;
                    double cu = Math.Clamp(op.CenterU, lo, hi);
                    double storyH = storyTopY - storyBotY;
                    if (storyH < 1.2) continue;
                    openings.Add(op with { CenterU = cu });
                }
                openings = openings.OrderBy(o => o.CenterU).ToList();

                // Skip overlapping openings
                var filtered = new List<WallOpeningInput>();
                double prevEnd = double.NegativeInfinity;
                foreach (var op in openings)
                {
                    double halfW = op.WidthM * 0.5;
                    double opMin = op.CenterU - halfW;
                    double opMax = op.CenterU + halfW;
                    if (opMin < prevEnd - 0.01) continue; // overlap
                    filtered.Add(op);
                    prevEnd = opMax;
                }

                string faceId = face.side;
                string storyTag = s == 1 ? "s1" : "s2";

                if (filtered.Count == 0)
                {
                    // Full solid wall
                    AddWallBox(elements, face, face.minU, face.maxU, storyBotY, storyTopY, face.minN, face.maxN,
                        face.uIsX, material, s, $"{faceId}-{storyTag}-solid");
                    continue;
                }

                // Emit piers between openings
                double cursor = face.minU;
                int idx = 0;
                foreach (var op in filtered)
                {
                    double halfW = op.WidthM * 0.5;
                    double opMin = op.CenterU - halfW;
                    double opMax = op.CenterU + halfW;

                    // Pier from cursor to opMin
                    if (opMin - cursor >= 0.04)
                    {
                        AddWallBox(elements, face, cursor, opMin, storyBotY, storyTopY, face.minN, face.maxN,
                            face.uIsX, material, s, $"{faceId}-{storyTag}-pier{idx}");
                    }
                    cursor = opMax;
                    idx++;
                }
                // Final pier
                if (face.maxU - cursor >= 0.04)
                {
                    AddWallBox(elements, face, cursor, face.maxU, storyBotY, storyTopY, face.minN, face.maxN,
                        face.uIsX, material, s, $"{faceId}-{storyTag}-pier{idx}");
                }

                // For each opening: emit apron (below sill), lintel (above header), and frame
                foreach (var op in filtered)
                {
                    double halfW = op.WidthM * 0.5;
                    double opMin = op.CenterU - halfW;
                    double opMax = op.CenterU + halfW;
                    bool isDoor = string.Equals(op.Kind, "door", StringComparison.OrdinalIgnoreCase);
                    double relSill = isDoor ? 0.0 : Math.Clamp(op.SillHeightM, 0.5, Math.Max(0.5, (storyTopY - storyBotY) * 0.40));
                    double sillY = storyBotY + relSill;
                    double headerY = Math.Min(storyTopY - 0.14, sillY + Math.Max(0.75, op.HeightM));
                    if (headerY - sillY < 0.35) { sillY = storyBotY + (isDoor ? 0.0 : 0.45); headerY = storyTopY - 0.12; }

                    // Below-sill apron for windows
                    if (!isDoor && sillY - storyBotY >= 0.04)
                    {
                        AddWallBox(elements, face, opMin, opMax, storyBotY, sillY, face.minN, face.maxN,
                            face.uIsX, material, s, $"{faceId}-{storyTag}-{op.Id}-apron");
                    }

                    // Above-header lintel
                    if (storyTopY - headerY >= 0.04)
                    {
                        AddWallBox(elements, face, opMin, opMax, headerY, storyTopY, face.minN, face.maxN,
                            face.uIsX, material, s, $"{faceId}-{storyTag}-{op.Id}-lintel");
                    }

                    // Door: leave completely open (no frame)
                    if (isDoor) continue;

                    // Window: thin recessed glazing pane
                    double paneT = 0.05;
                    double paneMinN = (face.minN + face.maxN) * 0.5 - paneT * 0.5;
                    double paneMaxN = (face.minN + face.maxN) * 0.5 + paneT * 0.5;
                    AddWallBox(elements, face, opMin, opMax, sillY, headerY, paneMinN, paneMaxN,
                        face.uIsX, MaterialClass.Glass, s, $"{faceId}-{storyTag}-{op.Id}-glazing",
                        ElementRole.OpeningFrame);
                }
            }
        }
    }

    private static void AddWallBox(
        List<MassElement> elements,
        (string side, double minU, double maxU, double minN, double maxN, bool uIsX) face,
        double minU, double maxU, double minV, double maxV,
        double minN, double maxN, bool uIsX,
        string material, int story, string id, string role = ElementRole.ExteriorWall)
    {
        if (maxU - minU < 0.04 || maxV - minV < 0.04 || maxN - minN < 0.04) return;
        if (uIsX)
        {
            elements.Add(MassElement.BoxBounds(id, role, material, story,
                minU, maxU, minV, maxV, minN, maxN, id));
        }
        else
        {
            elements.Add(MassElement.BoxBounds(id, role, material, story,
                minN, maxN, minV, maxV, minU, maxU, id));
        }
    }

    private static void BuildInterior(
        List<MassElement> elements,
        MassingFootprintInput input,
        double w, double d, double wallT,
        double baseY, double wallTopY, double level2Y, int stories)
    {
        // Interior Partition Wall at x = w * 0.5
        double partX = w * 0.5;
        double partT = 0.15;
        double partMinX = partX - partT * 0.5;
        double partMaxX = partX + partT * 0.5;
        double partMinZ = wallT;
        double partMaxZ = d - wallT;
        double partTopY = wallTopY;

        // Central doorway gap: 1.1m wide, centered in Z
        double doorW = 1.1;
        double doorCenterZ = d * 0.5;
        double doorMinZ = doorCenterZ - doorW * 0.5;
        double doorMaxZ = doorCenterZ + doorW * 0.5;
        double doorTopY = baseY + 2.1;

        string prov = string.IsNullOrWhiteSpace(input.Provenance.SurveyId) ? input.BuildingId : input.Provenance.SurveyId;
        // Left segment
        if (doorMinZ - partMinZ >= 0.04)
        {
            elements.Add(MassElement.BoxBounds(
                "partition-left", ElementRole.InteriorWall, MaterialClass.Timber, 1,
                partMinX, partMaxX, baseY, partTopY, partMinZ, doorMinZ, $"{prov}:interior-partition"));
        }
        // Right segment
        if (partMaxZ - doorMaxZ >= 0.04)
        {
            elements.Add(MassElement.BoxBounds(
                "partition-right", ElementRole.InteriorWall, MaterialClass.Timber, 1,
                partMinX, partMaxX, baseY, partTopY, doorMaxZ, partMaxZ, $"{prov}:interior-partition"));
        }
        // Lintel above doorway
        if (partTopY - doorTopY >= 0.04)
        {
            elements.Add(MassElement.BoxBounds(
                "partition-lintel", ElementRole.InteriorWall, MaterialClass.Timber, 1,
                partMinX, partMaxX, doorTopY, partTopY, doorMinZ, doorMaxZ, $"{prov}:interior-partition"));
        }

        // Hearth & Chimney
        double hearthW = 1.4, hearthD = 1.1, hearthH = 1.0;
        double hearthX = input.ChimneySide == "west" ? wallT + 0.55 : w - wallT - 0.55;
        double hearthZ = d * 0.5;
        elements.Add(MassElement.BoxBounds(
            "hearth", ElementRole.Hearth, MaterialClass.HearthMasonry, 1,
            hearthX - hearthW * 0.5, hearthX + hearthW * 0.5,
            baseY, baseY + hearthH,
            hearthZ - hearthD * 0.5, hearthZ + hearthD * 0.5, $"{prov}:hearth"));

        double chimW = 0.85, chimD = 0.85;
        double chimTopY = Math.Max(input.RidgeHeightM, wallTopY) + 0.85;
        elements.Add(MassElement.BoxBounds(
            "chimney-shaft", ElementRole.Chimney, MaterialClass.Brick, 1,
            hearthX - chimW * 0.5, hearthX + chimW * 0.5,
            baseY, chimTopY,
            hearthZ - chimD * 0.5, hearthZ + chimD * 0.5, $"{prov}:chimney"));

        // Multi-Story: Level 2 Floor Slab with stairwell cutout + staircase
        if (stories >= 2)
        {
            double stairMinX = wallT + 0.35;
            double stairMaxX = Math.Min(w * 0.38, stairMinX + 1.35);
            double stairMinZ = wallT + 0.4;
            double stairMaxZ = Math.Min(d - wallT - 0.4, stairMinZ + 2.8);
            double slabT = 0.18;
            double slabBotY = level2Y - slabT;

            // East main slab
            if (w - wallT - stairMaxX >= 0.04)
            {
                elements.Add(MassElement.BoxBounds(
                    "l2-slab-east", ElementRole.FloorSlab, MaterialClass.Timber, 2,
                    stairMaxX, w - wallT, slabBotY, level2Y, wallT, d - wallT, $"{prov}:floor-l2"));
            }
            // South landing strip
            if (d - wallT - stairMaxZ >= 0.15)
            {
                elements.Add(MassElement.BoxBounds(
                    "l2-slab-south", ElementRole.FloorSlab, MaterialClass.Timber, 2,
                    stairMinX, stairMaxX, slabBotY, level2Y, stairMaxZ, d - wallT, $"{prov}:floor-l2"));
            }
            // North strip
            if (stairMinZ - wallT >= 0.15)
            {
                elements.Add(MassElement.BoxBounds(
                    "l2-slab-north", ElementRole.FloorSlab, MaterialClass.Timber, 2,
                    stairMinX, stairMaxX, slabBotY, level2Y, wallT, stairMinZ, $"{prov}:floor-l2"));
            }
            // West strip (between wall and stairwell)
            if (stairMinX - wallT >= 0.15)
            {
                elements.Add(MassElement.BoxBounds(
                    "l2-slab-west", ElementRole.FloorSlab, MaterialClass.Timber, 2,
                    wallT, stairMinX, slabBotY, level2Y, stairMinZ, stairMaxZ, $"{prov}:floor-l2"));
            }

            // 8 stepped treads
            int treads = 8;
            double risePerTread = (level2Y - slabT - baseY) / treads;
            double treadDepth = (stairMaxZ - stairMinZ) / treads;
            for (int i = 0; i < treads; i++)
            {
                double treadBotY = baseY + i * risePerTread;
                double treadTopY = baseY + (i + 1) * risePerTread;
                double tzMin = stairMinZ + i * treadDepth;
                double tzMax = stairMinZ + (i + 1) * treadDepth;
                if (treadTopY - treadBotY < 0.04) continue;
                elements.Add(MassElement.BoxBounds(
                    $"stair-tread-{i + 1}", ElementRole.Stair, MaterialClass.Timber, 1,
                    stairMinX, stairMaxX, treadBotY, treadTopY, tzMin, tzMax, $"{prov}:stair"));
            }
        }
    }
}
