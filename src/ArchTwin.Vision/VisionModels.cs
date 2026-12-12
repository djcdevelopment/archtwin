using System.Text.Json.Serialization;

namespace ArchTwin.Vision;

public sealed record PilotTarget(
    string ItemId,
    string SearchQuery,
    string WikiTitleHint);

public sealed record CatalogBuildingInfo(
    string Id,
    string SurveyId,
    string Title,
    string Subtitle,
    string StateRegion,
    string Archetype,
    string RoofForm,
    string PrimaryMaterial,
    string ThumbPath,
    string IrPath,
    string SourceUrl);

public sealed record PhotoCandidate(
    string Source,
    string PageTitle,
    string ImageUrl,
    string License,
    string Attribution,
    string Description,
    string WikiExtract,
    int Width,
    int Height,
    string LocalPath,
    double MeanSaturation,
    bool IsGrayscale,
    double ExteriorScore,
    double AestheticScore);

public sealed record BandColorStats(
    string RegionName,
    int SampledPixels,
    double MeanLuminance,
    double MeanSaturation,
    double WhiteRatio,
    double RedBrownBrickRatio,
    double GreenTealRatio,
    double DarkNeutralRatio,
    double WarmTanAdobeRatio,
    double CoolGrayRatio,
    string DominantHueBucket,
    string MeanHex);

public sealed record RegionColorSummary(
    int Width,
    int Height,
    double OverallMeanSaturation,
    bool IsLikelyGrayscale,
    BandColorStats WallBand,
    BandColorStats RoofBand,
    string WallCropPath,
    string RoofCropPath);

public sealed record ScoredLabel(string Material, double Score, string Prompt);

public sealed record ClipMaterialAudit(
    string TopWallMaterial,
    double TopWallMargin,
    IReadOnlyList<ScoredLabel> WallRankings,
    string TopRoofMaterial,
    double TopRoofMargin,
    IReadOnlyList<ScoredLabel> RoofRankings,
    double AestheticScore,
    float[] PhotoEmbedding,
    double ElapsedMs);

public sealed record VlmMaterialJudgment(
    [property: JsonPropertyName("lower_mat")] string LowerMat,
    [property: JsonPropertyName("upper_mat")] string UpperMat,
    [property: JsonPropertyName("roof_mat")] string RoofMat,
    [property: JsonPropertyName("dome_mat")] string? DomeMat,
    [property: JsonPropertyName("trim_mat")] string? TrimMat,
    [property: JsonPropertyName("story_count")] int StoryCount,
    [property: JsonPropertyName("window_bays")] int WindowBays,
    [property: JsonPropertyName("confidence")] double Confidence,
    [property: JsonPropertyName("evidence_notes")] string EvidenceNotes,
    [property: JsonPropertyName("daymark_pattern")] string? DaymarkPattern = null,
    [property: JsonPropertyName("albedo_tints")] Dictionary<string, string>? AlbedoTints = null);

public sealed record FleetAuditOutcome(
    string SeatUsed,
    string AuditMode,
    VlmMaterialJudgment Judgment,
    string RawJson,
    int OutputTokens,
    long ElapsedMs,
    int SchemaFailures);

public sealed record VisualGroundingRow(
    string ItemId,
    string PhotoSource,
    string PhotoUrl,
    string PhotoLicense,
    string PhotoTitle,
    string LocalCachePath,
    string ClipLowerMat,
    string ClipRoofMat,
    string ClipScoresJson,
    string ColorStatsJson,
    string VlmSeat,
    string AuditMode,
    string VlmJson,
    string ResolvedLowerMat,
    string ResolvedUpperMat,
    string ResolvedRoofMat,
    string ResolvedDomeMat,
    double Confidence,
    double DriftBefore,
    double DriftAfter,
    double ClipSimBefore,
    double ClipSimAfter,
    string EvidenceNotes,
    string VerifiedUtc,
    string DaymarkPattern = "none",
    string AlbedoTintsJson = "{}");

public sealed record FleetVisionPosture(
    string ActiveConfiguration,
    string? LiveVisionSeat,
    IReadOnlyList<string> OnlineGpuSeats,
    bool PerceptionOnline,
    string PerceptionDetail);
