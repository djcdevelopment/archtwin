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
        string archType = (input.Extravagant?.Archetype ?? "standard").Trim().ToLowerInvariant();
        bool isPolygonalBody = archType is "octagon_house" or "round_barn";
        string worldKit = (input.Extravagant?.WorldKitKind ?? "").Trim().ToLowerInvariant();
        bool isStandaloneWorldKit = worldKit is
            "stone_arch_viaduct" or "suspension_bridge" or "dam_and_lock" or
            "water_tower" or "fire_lookout" or "windmill" or "blast_furnace" or
            "obelisk" or "triumphal_arch" or "gazebo_pavilion" or "pueblo_terraces" or
            "historic_ship" or "timber_pier" or
            "timber_trestle" or "railroad_roundhouse" or "drawbridge" or
            "star_fort" or "mine_headframe" or "radar_observatory";
        bool isOpenTruss = input.Extravagant?.HasOpenTrussBridge == true;
        bool isMansard = input.Extravagant?.IsMansardRoof == true
            || string.Equals(input.RoofForm, "mansard", StringComparison.OrdinalIgnoreCase);

        if (isOpenTruss || isStandaloneWorldKit)
        {
            // Standalone civil engineering / world-builder structure: emitted cleanly by dedicated kit builders without enclosed house walls.
        }
        else if (isPolygonalBody)
        {
            BuildPolygonalEnvelope(elements, input, prov, archType == "octagon_house" ? 8 : 16, w, d, wallT, baseY, wallTopY, level2Y, stories);
        }
        else
        {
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

            // 5. Roof (skip duplicate gable when ExtravagantFormBuilder emits a clean Mansard roof!)
            if (!isMansard)
                RoofMassingBuilder.AppendRoofAndDormers(elements, input, wallTopY);
        }

        // 5b. Appendages, Extravagant Features & Discovery-Driven Architectural Primitives
        if (!isStandaloneWorldKit)
        {
            AppendageMassingBuilder.AppendWingsAndPortico(elements, input, baseY, wallTopY);
            ExtravagantFormBuilder.AppendExtravagantFeatures(elements, input, baseY, wallTopY);
            OrnateArcadeBuilder.AppendOrnateArcade(elements, input, baseY, wallTopY);
            BatteredGradeBuilder.AppendBatteredGrade(elements, input, baseY, wallTopY);
            CruciformAndBastionBuilder.AppendCruciformAndBastions(elements, input, baseY, wallTopY);
        }
        TrussAndCanopyBuilder.AppendTrussAndCanopy(elements, input, baseY, wallTopY);
        SpansAndWaterBuilder.AppendSpansAndWater(elements, input, baseY, wallTopY);
        TowersAndIndustryBuilder.AppendTowersAndIndustry(elements, input, baseY, wallTopY);
        LandmarksAndPropsBuilder.AppendLandmarksAndProps(elements, input, baseY, wallTopY);
        HeavyInfraAndDefenseBuilder.AppendHeavyInfraAndDefense(elements, input, baseY, wallTopY);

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

    private static void BuildPolygonalEnvelope(
        List<MassElement> elements,
        MassingFootprintInput input,
        string prov,
        int sides,
        double w, double d, double wallT,
        double baseY, double wallTopY, double level2Y, int stories)
    {
        double cx = w * 0.5, cz = d * 0.5;
        double outerR = Math.Max(2.2, Math.Min(w, d) * 0.5);
        double apothem = outerR * Math.Cos(Math.PI / sides);
        double faceLen = 2.0 * outerR * Math.Sin(Math.PI / sides) + wallT * 0.45;
        double ridgeY = Math.Max(wallTopY + 1.4, input.RidgeHeightM);

        // Foundation & Floor slabs (polygonal cylinders)
        if (input.HasFoundationPlinth && baseY > 0.22)
        {
            elements.Add(MassElement.Cylinder("poly-foundation", ElementRole.Foundation, MaterialClass.Stone, 0,
                cx, 0.0, cz, outerR + 0.08, outerR + 0.08, baseY - 0.16, sides, 180.0 / sides, $"{prov}:foundation"));
        }
        elements.Add(MassElement.Cylinder("poly-floor-l1", ElementRole.FloorSlab, MaterialClass.Timber, 1,
            cx, Math.Max(0.0, baseY - 0.16), cz, outerR, outerR, 0.16, sides, 180.0 / sides, $"{prov}:floor-l1"));

        // Perimeter faceted walls with recessed sash windows + front south entry door (hollow interior for Floor Slice!)
        for (int s = 1; s <= stories; s++)
        {
            double y0 = s == 1 ? baseY : level2Y;
            double y1 = s == 1 ? (stories >= 2 ? level2Y : wallTopY) : wallTopY;
            double sh = y1 - y0;
            string mat = s == 1 ? input.LowerWallMaterial : input.UpperWallMaterial;

            for (int i = 0; i < sides; i++)
            {
                double ang = (2.0 * Math.PI * i / sides) + (Math.PI * 0.5); // i=0 faces +Z South!
                double nx = Math.Cos(ang), nz = Math.Sin(ang);
                double wallR = apothem - wallT * 0.5;
                double wx = cx + wallR * nx;
                double wz = cz + wallR * nz;
                double yawDeg = Math.Atan2(nx, nz) * 180.0 / Math.PI;

                bool isSouthDoor = s == 1 && i == 0;
                bool hasWin = !isSouthDoor && (sides <= 8 || i % 2 == 0) && faceLen >= 1.8 && sh >= 1.8;

                if (!isSouthDoor && !hasWin)
                {
                    elements.Add(MassElement.Box($"poly-w-s{s}-{i}", ElementRole.ExteriorWall, mat, s,
                        wx, (y0 + y1) * 0.5, wz, faceLen, sh, wallT, yawDeg, $"{prov}:poly-wall"));
                    continue;
                }

                double opW = isSouthDoor ? Math.Min(1.25, faceLen * 0.35) : Math.Min(1.20, faceLen * 0.38);
                double opBot = isSouthDoor ? y0 : y0 + Math.Clamp(0.85, 0.5, sh * 0.38);
                double opTop = isSouthDoor ? Math.Min(y1 - 0.25, y0 + 2.15) : Math.Min(y1 - 0.25, opBot + 1.30);
                double pierW = (faceLen - opW) * 0.5;
                double tx = Math.Cos(yawDeg * Math.PI / 180.0), tz = -Math.Sin(yawDeg * Math.PI / 180.0);
                double off = (opW + pierW) * 0.5;

                if (pierW >= 0.08)
                {
                    elements.Add(MassElement.Box($"poly-pl-s{s}-{i}", ElementRole.ExteriorWall, mat, s,
                        wx - tx * off, (y0 + y1) * 0.5, wz - tz * off, pierW, sh, wallT, yawDeg, $"{prov}:poly-wall"));
                    elements.Add(MassElement.Box($"poly-pr-s{s}-{i}", ElementRole.ExteriorWall, mat, s,
                        wx + tx * off, (y0 + y1) * 0.5, wz + tz * off, pierW, sh, wallT, yawDeg, $"{prov}:poly-wall"));
                }
                if (!isSouthDoor && opBot - y0 >= 0.06)
                {
                    elements.Add(MassElement.Box($"poly-ap-s{s}-{i}", ElementRole.ExteriorWall, mat, s,
                        wx, (y0 + opBot) * 0.5, wz, opW, opBot - y0, wallT, yawDeg, $"{prov}:poly-wall"));
                }
                if (y1 - opTop >= 0.06)
                {
                    elements.Add(MassElement.Box($"poly-ln-s{s}-{i}", ElementRole.ExteriorWall, mat, s,
                        wx, (opTop + y1) * 0.5, wz, opW, y1 - opTop, wallT, yawDeg, $"{prov}:poly-wall"));
                }
                if (!isSouthDoor)
                {
                    elements.Add(MassElement.Box($"poly-gl-s{s}-{i}", ElementRole.OpeningFrame, MaterialClass.Glass, s,
                        wx, (opBot + opTop) * 0.5, wz, opW, opTop - opBot, 0.05, yawDeg, $"{prov}:window"));
                }
            }
        }

        // Hollow interior: central core partitions, hearth, Level 2 ring floor & stairs
        if (input.IncludeInterior)
        {
            double innerR = Math.Max(1.0, apothem - wallT - 0.15);
            elements.Add(MassElement.BoxBounds("poly-part-1", ElementRole.InteriorWall, MaterialClass.WarmPlaster, 1,
                cx - 0.08, cx + 0.08, baseY, wallTopY, cz - innerR * 0.75, cz - 0.65, $"{prov}:interior"));
            elements.Add(MassElement.BoxBounds("poly-part-2", ElementRole.InteriorWall, MaterialClass.WarmPlaster, 1,
                cx - 0.08, cx + 0.08, baseY, wallTopY, cz + 0.65, cz + innerR * 0.75, $"{prov}:interior"));
            elements.Add(MassElement.BoxBounds("poly-hearth", ElementRole.Hearth, MaterialClass.HearthMasonry, 1,
                cx - 0.65, cx + 0.65, baseY, baseY + 1.0, cz - 0.55, cz + 0.55, $"{prov}:hearth"));
            if (stories >= 2)
            {
                elements.Add(MassElement.Cylinder("poly-floor-l2", ElementRole.FloorSlab, MaterialClass.Timber, 2,
                    cx, level2Y - 0.18, cz, outerR - wallT, outerR - wallT, 0.18, sides, 180.0 / sides, $"{prov}:floor-l2"));
                for (int t = 0; t < 8; t++)
                {
                    double ty0 = baseY + t * ((level2Y - 0.18 - baseY) / 8.0);
                    double ty1 = baseY + (t + 1) * ((level2Y - 0.18 - baseY) / 8.0);
                    elements.Add(MassElement.BoxBounds($"poly-stair-{t}", ElementRole.Stair, MaterialClass.Timber, 1,
                        cx + 0.7, cx + 1.8, ty0, ty1, cz - 1.2 + t * 0.30, cz - 0.9 + t * 0.30, $"{prov}:stair"));
                }
            }
        }

        // Authentic faceted 8-sided / 16-sided octagonal or gambrel round roof (ZERO rectangular gable collision!)
        double roofR = outerR + 0.45;
        double roofH = ridgeY - wallTopY;
        double rotOff = 180.0 / sides;
        if (string.Equals(input.RoofForm, "gambrel", StringComparison.OrdinalIgnoreCase) && roofH >= 2.2)
        {
            double knH = roofH * 0.55;
            double knR = roofR * 0.66;
            elements.Add(MassElement.Cylinder("poly-roof-lower", ElementRole.RoofSlope, input.RoofMaterial, 99,
                cx, wallTopY, cz, roofR, knR, knH, sides, rotOff, $"{prov}:poly-gambrel"));
            elements.Add(MassElement.Cylinder("poly-roof-upper", ElementRole.RoofSlope, input.RoofMaterial, 99,
                cx, wallTopY + knH, cz, knR, Math.Max(0.45, roofR * 0.14), roofH - knH, sides, rotOff, $"{prov}:poly-gambrel"));
        }
        else
        {
            elements.Add(MassElement.Cylinder("poly-roof-hip", ElementRole.RoofSlope, input.RoofMaterial, 99,
                cx, wallTopY, cz, roofR, Math.Max(0.45, roofR * 0.14), roofH, sides, rotOff, $"{prov}:poly-roof"));
        }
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
