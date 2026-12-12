using System.Text.Json;
using System.Text.Json.Serialization;

namespace ArchTwin.Core;

/// <summary>
/// Canonical game-agnostic architectural material classes (no game-engine prefabs).
/// </summary>
public static class MaterialClass
{
    public const string Timber = "timber";
    public const string Log = "log";
    public const string Stone = "stone";
    public const string Brick = "brick";
    public const string Concrete = "concrete";
    public const string Shingle = "shingle";
    public const string Slate = "slate";
    public const string Metal = "metal";
    public const string Glass = "glass";
    public const string HearthMasonry = "hearth_masonry";
    public const string PaintedClapboard = "painted_clapboard";
    public const string BarnRed = "barn_red";
    public const string Limestone = "limestone";
    public const string CopperPatina = "copper_patina";
    public const string Terracotta = "terracotta";
    public const string WroughtIron = "wrought_iron";
    public const string WarmPlaster = "warm_plaster";
}

/// <summary>
/// Semantic architectural roles used for CAD layer grouping, glTF node hierarchy, and floor-slice filtering.
/// </summary>
public static class ElementRole
{
    public const string Foundation = "foundation";
    public const string ExteriorWall = "wall_exterior";
    public const string InteriorWall = "wall_interior";
    public const string FloorSlab = "floor_slab";
    public const string Stair = "stair";
    public const string Hearth = "hearth";
    public const string Chimney = "chimney";
    public const string RoofSlope = "roof_slope";
    public const string GableEnd = "gable_end";
    public const string Dormer = "dormer";
    public const string Column = "column";
    public const string Beam = "beam";
    public const string PorticoRoof = "portico_roof";
    public const string PorchDeck = "porch_deck";
    public const string WingWall = "wing_wall";
    public const string WingRoof = "wing_roof";
    public const string OpeningFrame = "opening_frame";
    public const string Tower = "tower";
    public const string Dome = "dome";
    public const string Cupola = "cupola";
    public const string Lantern = "lantern";
    public const string Arch = "arch";
    public const string Balustrade = "balustrade";
    public const string WindowMullion = "window_mullion";
    public const string InteriorLight = "interior_light";
    public const string BridgeTruss = "bridge_truss";
}

public sealed record MaterialVisual(float R, float G, float B, float Roughness, float Metallic, string Hex, string Label);

public static class MaterialPalette
{
    private static readonly Dictionary<string, MaterialVisual> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        [MaterialClass.Timber] = new(0.76f, 0.59f, 0.40f, 0.78f, 0.0f, "#C29666", "Timber"),
        [MaterialClass.Log] = new(0.55f, 0.37f, 0.23f, 0.85f, 0.0f, "#8C5E3B", "Hewn Log"),
        [MaterialClass.Stone] = new(0.58f, 0.61f, 0.65f, 0.88f, 0.0f, "#949CA6", "Stone"),
        [MaterialClass.Brick] = new(0.66f, 0.33f, 0.25f, 0.86f, 0.0f, "#A85440", "Brick"),
        [MaterialClass.Concrete] = new(0.67f, 0.69f, 0.71f, 0.90f, 0.0f, "#ABB0B5", "Concrete"),
        [MaterialClass.Shingle] = new(0.32f, 0.42f, 0.52f, 0.82f, 0.0f, "#526B85", "Shingle"),
        [MaterialClass.Slate] = new(0.24f, 0.33f, 0.44f, 0.74f, 0.05f, "#3D5470", "Slate"),
        [MaterialClass.Metal] = new(0.48f, 0.56f, 0.64f, 0.45f, 0.55f, "#7A8FA3", "Metal"),
        [MaterialClass.Glass] = new(0.55f, 0.78f, 0.88f, 0.18f, 0.10f, "#8CC7E0", "Glazing"),
        [MaterialClass.HearthMasonry] = new(0.74f, 0.43f, 0.31f, 0.88f, 0.0f, "#BD6E4F", "Hearth Masonry"),
        [MaterialClass.PaintedClapboard] = new(0.89f, 0.87f, 0.82f, 0.72f, 0.0f, "#E3DDD0", "Painted Clapboard"),
        [MaterialClass.BarnRed] = new(0.60f, 0.22f, 0.17f, 0.84f, 0.0f, "#99382B", "Barn Red Timber"),
        [MaterialClass.Limestone] = new(0.82f, 0.79f, 0.71f, 0.82f, 0.0f, "#D1C9B5", "Carved Limestone"),
        [MaterialClass.CopperPatina] = new(0.32f, 0.60f, 0.52f, 0.52f, 0.45f, "#529985", "Copper Patina"),
        [MaterialClass.Terracotta] = new(0.76f, 0.38f, 0.25f, 0.80f, 0.0f, "#C26140", "Terracotta Tile"),
        [MaterialClass.WroughtIron] = new(0.22f, 0.25f, 0.29f, 0.42f, 0.72f, "#38404A", "Wrought Iron"),
        [MaterialClass.WarmPlaster] = new(0.91f, 0.85f, 0.73f, 0.90f, 0.0f, "#E8D9BA", "Interior Plaster"),
    };

    public static MaterialVisual Get(string material) =>
        Map.TryGetValue(material ?? "", out var v) ? v : Map[MaterialClass.Timber];

    public static IReadOnlyDictionary<string, MaterialVisual> All => Map;
}

public sealed record WallOpeningInput(
    string Id,
    string WallSide,
    string Kind,
    double CenterU,
    double WidthM,
    double SillHeightM = 0.9,
    double HeightM = 1.35);

public sealed record WingInput(
    string Side,
    double WidthM,
    double DepthM,
    double EaveHeightM,
    string WallMaterial,
    string RoofMode);

public sealed record ExtravagantFeatureSpec(
    string Archetype = "standard",
    bool HasTower = false,
    double TowerRadiusM = 2.4,
    double TowerHeightM = 12.0,
    int TowerSides = 12,
    string TowerPosition = "front_center",
    bool HasDome = false,
    double DomeRadiusM = 3.2,
    double DomeHeightM = 3.4,
    string DomeMaterial = MaterialClass.CopperPatina,
    bool HasCupola = false,
    bool HasSpire = false,
    double SpireHeightM = 6.0,
    bool HasWrapPorch = false,
    bool IsMansardRoof = false,
    int BayWindowCount = 0,
    WingInput? SecondWing = null,
    bool HasWarmInteriorLighting = true,
    string BuildingCategory = "Historic Structures",
    string StateRegion = "USA",
    string YearBuilt = "",
    string ComplexityTier = "Standard",
    IReadOnlyList<string>? KnownGeometryLimits = null,
    bool HasOrnateArcade = false,
    int ArcadeBays = 5,
    bool IsDoubleTierArcade = false,
    bool HasBatteredGrade = false,
    bool HasCornerButtresses = false,
    bool HasCruciformPlan = false,
    bool HasFortBastion = false,
    bool HasOpenTrussBridge = false,
    bool HasCantileverCanopy = false,
    bool HasOnionDome = false,
    string WorldKitKind = "");

public sealed record MassingFootprintInput(
    string BuildingId,
    string Title,
    string Subtitle,
    double WidthM,
    double DepthM,
    double EaveHeightM,
    double RidgeHeightM,
    string RidgeAxis,
    string RoofForm,
    string LowerWallMaterial,
    string UpperWallMaterial,
    string RoofMaterial,
    bool HasFoundationPlinth,
    bool HasPorch,
    bool HasPortico,
    string? ChimneySide,
    int DormerCount,
    bool IncludeInterior,
    IReadOnlyList<WallOpeningInput> Openings,
    WingInput? SecondaryWing,
    ProvenanceReceipt Provenance,
    ExtravagantFeatureSpec? Extravagant = null);

public sealed record ProvenanceReceipt(
    string Archive,
    string SurveyId,
    string BuildingId,
    string SourceUrl,
    string License,
    string SheetCitation,
    double ReconciliationMaxDeltaMm,
    double ReconciliationGateMm,
    string SolverStatus,
    string CompilationMethod,
    IReadOnlyList<string> EvidenceTags,
    string CompiledAtUtc,
    string IrSha256 = "");

public sealed record EnvelopeSummary(
    double WidthM,
    double DepthM,
    double EaveHeightM,
    double RidgeHeightM,
    double RoofPitchDeg,
    string RoofForm,
    int Stories);

public sealed record FloorLevelMarker(
    int StoryIndex,
    string Label,
    double ElevationM);

/// <summary>
/// Closed, watertight solid primitive in right-handed metric coordinates (+X East, +Y Up, +Z South).
/// Supported PrimitiveKind values:
/// - "box": Center[3], Size[3], YawDeg
/// - "extruded_poly": ExtrudeAxis ("x"|"y"|"z"), ExtrudeMin, ExtrudeMax, Profile2D (CCW 2D loop)
/// - "frustum": BaseMinX, BaseMaxX, BaseMinZ, BaseMaxZ, BaseY, TopMinX, TopMaxX, TopMinZ, TopMaxZ, TopY
/// - "cylinder": Center[3] (base center x,baseY,z), RadiusBottom, RadiusTop, Height, Sides (6..24)
/// - "dome": Center[3] (base center x,baseY,z), RadiusBottom, Height, Sides (8..24), Rings (4..8)
/// </summary>
public sealed record MassElement(
    string Id,
    string Role,
    string Material,
    int StoryIndex,
    string PrimitiveKind,
    string ProvenanceRef,
    double[]? Center = null,
    double[]? Size = null,
    double YawDeg = 0.0,
    string? ExtrudeAxis = null,
    double ExtrudeMin = 0.0,
    double ExtrudeMax = 0.0,
    double[][]? Profile2D = null,
    double BaseMinX = 0.0,
    double BaseMaxX = 0.0,
    double BaseMinZ = 0.0,
    double BaseMaxZ = 0.0,
    double BaseY = 0.0,
    double TopMinX = 0.0,
    double TopMaxX = 0.0,
    double TopMinZ = 0.0,
    double TopMaxZ = 0.0,
    double TopY = 0.0,
    double RadiusBottom = 0.0,
    double RadiusTop = 0.0,
    double Height = 0.0,
    int Sides = 0,
    int Rings = 0)
{
    public static MassElement Box(
        string id, string role, string material, int storyIndex,
        double cx, double cy, double cz,
        double sx, double sy, double sz,
        double yawDeg = 0.0, string provenanceRef = "") =>
        new(id, role, material, storyIndex, "box", provenanceRef,
            Center: [cx, cy, cz], Size: [sx, sy, sz], YawDeg: yawDeg);

    public static MassElement BoxBounds(
        string id, string role, string material, int storyIndex,
        double minX, double maxX, double minY, double maxY, double minZ, double maxZ,
        string provenanceRef = "") =>
        Box(id, role, material, storyIndex,
            (minX + maxX) * 0.5, (minY + maxY) * 0.5, (minZ + maxZ) * 0.5,
            Math.Max(0.04, maxX - minX), Math.Max(0.04, maxY - minY), Math.Max(0.04, maxZ - minZ),
            0.0, provenanceRef);

    public static MassElement ExtrudedPoly(
        string id, string role, string material, int storyIndex,
        string extrudeAxis, double extrudeMin, double extrudeMax,
        double[][] profile2D, string provenanceRef = "") =>
        new(id, role, material, storyIndex, "extruded_poly", provenanceRef,
            ExtrudeAxis: extrudeAxis, ExtrudeMin: extrudeMin, ExtrudeMax: extrudeMax, Profile2D: profile2D);

    public static MassElement Frustum(
        string id, string role, string material, int storyIndex,
        double baseMinX, double baseMaxX, double baseMinZ, double baseMaxZ, double baseY,
        double topMinX, double topMaxX, double topMinZ, double topMaxZ, double topY,
        string provenanceRef = "") =>
        new(id, role, material, storyIndex, "frustum", provenanceRef,
            BaseMinX: baseMinX, BaseMaxX: baseMaxX, BaseMinZ: baseMinZ, BaseMaxZ: baseMaxZ, BaseY: baseY,
            TopMinX: topMinX, TopMaxX: topMaxX, TopMinZ: topMinZ, TopMaxZ: topMaxZ, TopY: topY);

    public static MassElement Cylinder(
        string id, string role, string material, int storyIndex,
        double cx, double baseY, double cz,
        double radiusBottom, double radiusTop, double height,
        int sides = 12, double yawDeg = 0.0, string provenanceRef = "") =>
        new(id, role, material, storyIndex, "cylinder", provenanceRef,
            Center: [cx, baseY, cz], YawDeg: yawDeg,
            RadiusBottom: Math.Max(0.04, radiusBottom),
            RadiusTop: Math.Max(0.04, radiusTop),
            Height: Math.Max(0.04, height),
            Sides: Math.Clamp(sides, 4, 32));

    public static MassElement Dome(
        string id, string role, string material, int storyIndex,
        double cx, double baseY, double cz,
        double radiusBottom, double height,
        int sides = 16, int rings = 6, string provenanceRef = "") =>
        new(id, role, material, storyIndex, "dome", provenanceRef,
            Center: [cx, baseY, cz],
            RadiusBottom: Math.Max(0.08, radiusBottom),
            Height: Math.Max(0.08, height),
            Sides: Math.Clamp(sides, 6, 32),
            Rings: Math.Clamp(rings, 3, 12));
}

public sealed record ArchitecturalMassingIR(
    string Schema,
    string CoordinateSystem,
    string BuildingId,
    string Title,
    string Subtitle,
    ProvenanceReceipt Provenance,
    EnvelopeSummary Envelope,
    IReadOnlyList<FloorLevelMarker> FloorLevels,
    IReadOnlyList<MassElement> Elements)
{
    public const string CurrentSchema = "ArchTwinMassingIR.v1";
    public const string RightHandedYUpMeters = "right-handed-y-up-meters";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static ArchitecturalMassingIR FromJson(string json) =>
        JsonSerializer.Deserialize<ArchitecturalMassingIR>(json, JsonOptions)
        ?? throw new InvalidDataException("Failed to deserialize ArchitecturalMassingIR.");
}
