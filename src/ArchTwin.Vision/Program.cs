using System.Globalization;
using System.Text.Json;
using ArchTwin.Core;
using ArchTwin.Vision;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("ArchTwin.Vision — Sovereign Local Visual Grounding & Material Fidelity Auditor (.NET 10)");
    Console.WriteLine("Usage:");
    Console.WriteLine("  archtwin-vision inspect-fleet");
    Console.WriteLine("  archtwin-vision audit-pilot [--db data/loc-master.db] [--catalog web/catalog] [--cache data/vision-cache] [--only id1,id2]");
    Console.WriteLine("  archtwin-vision score-after [--db data/loc-master.db] [--catalog web/catalog] [--only id1,id2]");
    return 0;
}

string cmd = args[0].Trim().ToLowerInvariant();
string dbPath = "data/loc-master.db";
string catalogDir = "web/catalog";
string cacheRoot = "data/vision-cache";
HashSet<string>? onlyIds = null;

for (int i = 1; i < args.Length; i++)
{
    if (args[i] == "--db" && i + 1 < args.Length) dbPath = args[++i];
    else if (args[i] == "--catalog" && i + 1 < args.Length) catalogDir = args[++i];
    else if (args[i] == "--cache" && i + 1 < args.Length) cacheRoot = args[++i];
    else if (args[i] == "--only" && i + 1 < args.Length)
    {
        onlyIds = new HashSet<string>(
            args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);
    }
}

// Slice V1 — 10 live-catalog landmarks spanning Alaskan Russian Orthodox churches, Southwest adobe missions,
// coastal lighthouses, red-brick fort, Greek Revival white capitol, octagon house, and Romanesque brick church.
PilotTarget[] pilotTargets =
[
    new("ak0257", "Saint George Russian Orthodox Church Pribilof Alaska", "St. George the Great Martyr Orthodox Church"),
    new("az0061", "Mission San Xavier del Bac Tucson Arizona", "Mission San Xavier del Bac"),
    new("il0901", "Grosse Point Lighthouse Evanston Illinois", "Grosse Point Light"),
    new("nc0497", "Bodie Island Lighthouse North Carolina", "Bodie Island Lighthouse"),
    new("wi0110", "Edward Elderkin House Octagon House Elkhorn Wisconsin", "Edward Elderkin House"),
    new("ak0101", "Holy Ascension Russian Orthodox Church Unalaska Alaska", "Church of the Holy Ascension Unalaska"),
    new("nm0047", "El Santuario de Chimayo New Mexico", "El Santuario de Chimayo"),
    new("fl0132", "Fort Jefferson Dry Tortugas Florida", "Fort Jefferson (Florida)"),
    new("al0643", "Alabama State Capitol Montgomery Alabama", "Alabama State Capitol"),
    new("al0966", "Sixteenth Street Baptist Church Birmingham Alabama", "16th Street Baptist Church"),
];

using var perception = new OmenPerceptionClient();
using var auditor = new FleetVlmAuditor();

if (cmd == "inspect-fleet")
{
    var posture = await auditor.ProbeFleetPostureAsync(perception);
    Console.WriteLine(JsonSerializer.Serialize(posture, new JsonSerializerOptions { WriteIndented = true }));
    return posture.PerceptionOnline ? 0 : 1;
}

if (cmd == "audit-pilot")
{
    var posture = await auditor.ProbeFleetPostureAsync(perception);
    Console.WriteLine($"[Fleet] Active config: {posture.ActiveConfiguration} | Vision seat: {posture.LiveVisionSeat ?? "(none in active gear -> Planned Degraded Mode SG8)"}");
    Console.WriteLine($"[Fleet] Online GPU seats: {string.Join(", ", posture.OnlineGpuSeats)}");
    Console.WriteLine($"[Fleet] omen-perception (:18099): {(posture.PerceptionOnline ? "ONLINE" : "OFFLINE")} — {posture.PerceptionDetail}");
    if (!posture.PerceptionOnline)
    {
        Console.Error.WriteLine("[Fatal] omen-perception (:18099) is offline. Cannot run CLIP ViT-L-14 visual grounding.");
        return 2;
    }

    var catalog = LoadCatalogManifest(catalogDir);
    using var conn = VisualGroundingStore.Open(dbPath);
    using var fetcher = new WikimediaPhotoFetcher();

    var targets = onlyIds is null
        ? pilotTargets
        : pilotTargets.Where(t => onlyIds.Contains(t.ItemId)).ToArray();

    Console.WriteLine($"[Pilot] Running Slice V1 visual audit on {targets.Length} live catalog landmarks...");
    int succeeded = 0;
    int totalSchemaFailures = 0;

    foreach (var target in targets)
    {
        if (!catalog.TryGetValue(target.ItemId, out var info))
        {
            Console.Error.WriteLine($"[Skip] {target.ItemId} not found in {catalogDir}/manifest.json");
            continue;
        }

        Console.WriteLine($"\n=== [{target.ItemId}] {info.Title} ({info.StateRegion}) | Before: mat={info.PrimaryMaterial}, roof={info.RoofForm} ===");
        string itemCache = Path.Combine(cacheRoot, target.ItemId);

        // Preserve original Before 3D thumbnail & material snapshot safely in cache
        string beforeThumbCopy = Path.Combine(itemCache, "before_thumb.png");
        string beforeMetaPath = Path.Combine(itemCache, "before_meta.json");
        Directory.CreateDirectory(itemCache);
        if (!File.Exists(beforeThumbCopy) && File.Exists(info.ThumbPath))
            File.Copy(info.ThumbPath, beforeThumbCopy, overwrite: false);
        if (!File.Exists(beforeMetaPath))
        {
            var (bLower, bUpper, bRoof) = ReadIrMaterials(info.IrPath, info.PrimaryMaterial);
            File.WriteAllText(beforeMetaPath, JsonSerializer.Serialize(new
            {
                id = info.Id,
                title = info.Title,
                surveyId = info.SurveyId,
                stateRegion = info.StateRegion,
                archetype = info.Archetype,
                roofForm = info.RoofForm,
                primaryMaterial = info.PrimaryMaterial,
                lowerMat = bLower,
                upperMat = bUpper,
                roofMat = bRoof,
            }, new JsonSerializerOptions { WriteIndented = true }));
        }

        var photo = await fetcher.FetchBestExteriorColorPhotoAsync(target, info.StateRegion, itemCache, perception);
        Console.WriteLine($"  [Photo] {photo.Source}: {photo.PageTitle} ({photo.Width}x{photo.Height}, sat={photo.MeanSaturation:F3}, extScore={photo.ExteriorScore:F3}, lic={photo.License})");

        var colorStats = ImageRegionAnalyzer.AnalyzeAndCrop(photo.LocalPath, itemCache);
        Console.WriteLine($"  [Color] wall={colorStats.WallBand.DominantHueBucket}({colorStats.WallBand.MeanHex}, W={colorStats.WallBand.WhiteRatio:P0}, R={colorStats.WallBand.RedBrownBrickRatio:P0}) | roof={colorStats.RoofBand.DominantHueBucket}({colorStats.RoofBand.MeanHex}, G={colorStats.RoofBand.GreenTealRatio:P0}, R={colorStats.RoofBand.RedBrownBrickRatio:P0})");

        var clip = await perception.ClassifyMaterialsAsync(photo.LocalPath, colorStats.WallCropPath, colorStats.RoofCropPath);
        Console.WriteLine($"  [CLIP ] wall={clip.TopWallMaterial} (margin={clip.TopWallMargin:F4}) | roof={clip.TopRoofMaterial} (margin={clip.TopRoofMargin:F4}) | {clip.ElapsedMs:F0} ms");

        string beforeThumbForDrift = File.Exists(beforeThumbCopy) ? beforeThumbCopy : info.ThumbPath;
        var (simBefore, driftBefore) = await perception.ComputeDriftAsync(clip.PhotoEmbedding, beforeThumbForDrift);
        Console.WriteLine($"  [Drift] Before 3D vs Real Photo: CLIP cosine={simBefore:F4} (drift={driftBefore:F4})");

        var locCtx = VisualGroundingStore.LoadLocContext(conn, target.ItemId);
        var audit = await auditor.AuditLandmarkAsync(
            posture,
            info,
            locCtx?.Description ?? info.Subtitle,
            photo,
            colorStats,
            clip);

        totalSchemaFailures += audit.SchemaFailures;
        var j = audit.Judgment;
        Console.WriteLine($"  [Audit] seat={audit.SeatUsed} mode={audit.AuditMode} conf={j.Confidence:F2} ({audit.ElapsedMs} ms, {audit.OutputTokens} tok)");
        Console.WriteLine($"          -> lower={j.LowerMat}, upper={j.UpperMat}, roof={j.RoofMat}, dome={j.DomeMat ?? "-"} | {j.EvidenceNotes}");

        var clipJson = JsonSerializer.Serialize(new
        {
            top_wall = clip.TopWallMaterial,
            wall_margin = clip.TopWallMargin,
            top_roof = clip.TopRoofMaterial,
            roof_margin = clip.TopRoofMargin,
            aesthetic = clip.AestheticScore,
            wall_top5 = clip.WallRankings.Take(5).Select(x => new { x.Material, x.Score }),
            roof_top5 = clip.RoofRankings.Take(5).Select(x => new { x.Material, x.Score }),
        });

        var row = new VisualGroundingRow(
            ItemId: target.ItemId,
            PhotoSource: photo.Source,
            PhotoUrl: photo.ImageUrl,
            PhotoLicense: photo.License,
            PhotoTitle: photo.PageTitle,
            LocalCachePath: Path.GetFullPath(photo.LocalPath),
            ClipLowerMat: clip.TopWallMaterial,
            ClipRoofMat: clip.TopRoofMaterial,
            ClipScoresJson: clipJson,
            ColorStatsJson: JsonSerializer.Serialize(colorStats),
            VlmSeat: audit.SeatUsed,
            AuditMode: audit.AuditMode,
            VlmJson: audit.RawJson,
            ResolvedLowerMat: j.LowerMat,
            ResolvedUpperMat: j.UpperMat,
            ResolvedRoofMat: j.RoofMat,
            ResolvedDomeMat: j.DomeMat ?? "",
            Confidence: j.Confidence,
            DriftBefore: driftBefore,
            DriftAfter: driftBefore,
            ClipSimBefore: simBefore,
            ClipSimAfter: simBefore,
            EvidenceNotes: j.EvidenceNotes,
            VerifiedUtc: DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

        VisualGroundingStore.Upsert(conn, row);
        succeeded++;
    }

    Console.WriteLine($"\n[Done] Audited {succeeded}/{targets.Length} landmarks -> saved into {dbPath} (visual_grounding table; schemaFailures={totalSchemaFailures})");
    return succeeded == targets.Length ? 0 : 1;
}

if (cmd == "score-after")
{
    var catalog = LoadCatalogManifest(catalogDir);
    using var conn = VisualGroundingStore.Open(dbPath);
    var rows = VisualGroundingStore.LoadAll(conn);
    var targets = onlyIds is null
        ? rows.Values.OrderBy(r => r.ItemId).ToList()
        : rows.Values.Where(r => onlyIds.Contains(r.ItemId)).OrderBy(r => r.ItemId).ToList();

    Console.WriteLine($"[Drift-After] Scoring CLIP ViT-L-14 alignment on {targets.Count} recompiled After 3D thumbnails...");
    double sumBefore = 0, sumAfter = 0;
    int scored = 0;
    int appliedCount = 0;
    var reportItems = new List<object>();

    // Preserve pilot ordering so St. George Russian Orthodox Church is Row 1
    var orderLookup = pilotTargets
        .Select((p, idx) => (p.ItemId, idx))
        .ToDictionary(x => x.ItemId, x => x.idx, StringComparer.OrdinalIgnoreCase);
    targets = targets.OrderBy(r => orderLookup.TryGetValue(r.ItemId, out int idx) ? idx : 999).ThenBy(r => r.ItemId).ToList();

    foreach (var row in targets)
    {
        if (!catalog.TryGetValue(row.ItemId, out var info)) continue;
        if (!File.Exists(row.LocalCachePath) || !File.Exists(info.ThumbPath)) continue;

        var photoRes = await perception.ScoreImageAsync(row.LocalCachePath, prompt: null, returnEmbedding: true);
        var (simAfter, driftAfter) = await perception.ComputeDriftAsync(photoRes.Embedding!, info.ThumbPath);
        VisualGroundingStore.UpdateAfterDrift(conn, row.ItemId, driftAfter, simAfter);

        string itemCache = Path.Combine(cacheRoot, row.ItemId);
        string beforeThumb = Path.GetFullPath(Path.Combine(itemCache, "before_thumb.png"));
        string beforeMetaPath = Path.Combine(itemCache, "before_meta.json");
        string beforeMat = info.PrimaryMaterial;
        string beforeLower = "", beforeUpper = "", beforeRoof = "";
        if (File.Exists(beforeMetaPath))
        {
            using var bm = JsonDocument.Parse(File.ReadAllText(beforeMetaPath));
            var r = bm.RootElement;
            beforeMat = r.TryGetProperty("primaryMaterial", out var pm) ? (pm.GetString() ?? beforeMat) : beforeMat;
            beforeLower = r.TryGetProperty("lowerMat", out var bl) ? (bl.GetString() ?? "") : "";
            beforeUpper = r.TryGetProperty("upperMat", out var bu) ? (bu.GetString() ?? "") : "";
            beforeRoof = r.TryGetProperty("roofMat", out var br) ? (br.GetString() ?? "") : "";
        }

        double deltaSim = simAfter - row.ClipSimBefore;
        sumBefore += row.ClipSimBefore;
        sumAfter += simAfter;
        scored++;
        if (row.Confidence >= 0.75) appliedCount++;
        Console.WriteLine($"  {row.ItemId,-8} {info.Title,-44} | Before sim={row.ClipSimBefore:F4} -> After sim={simAfter:F4} (delta={deltaSim:+0.0000;-0.0000})");

        reportItems.Add(new
        {
            itemId = row.ItemId,
            surveyId = info.SurveyId,
            title = info.Title,
            stateRegion = info.StateRegion,
            archetype = info.Archetype,
            roofForm = info.RoofForm,
            beforeThumbPath = beforeThumb,
            realPhotoPath = Path.GetFullPath(row.LocalCachePath),
            afterThumbPath = Path.GetFullPath(info.ThumbPath),
            photoSource = row.PhotoSource,
            photoTitle = row.PhotoTitle,
            photoLicense = row.PhotoLicense,
            photoUrl = row.PhotoUrl,
            beforePrimaryMat = beforeMat,
            beforeLowerMat = beforeLower,
            beforeUpperMat = beforeUpper,
            beforeRoofMat = beforeRoof,
            beforeLowerHex = MaterialPalette.Get(beforeLower).Hex,
            beforeRoofHex = MaterialPalette.Get(beforeRoof).Hex,
            afterLowerMat = row.ResolvedLowerMat,
            afterUpperMat = row.ResolvedUpperMat,
            afterRoofMat = row.ResolvedRoofMat,
            afterDomeMat = row.ResolvedDomeMat,
            afterLowerHex = MaterialPalette.Get(row.ResolvedLowerMat).Hex,
            afterRoofHex = MaterialPalette.Get(row.ResolvedRoofMat).Hex,
            clipLowerMat = row.ClipLowerMat,
            clipRoofMat = row.ClipRoofMat,
            vlmSeat = row.VlmSeat,
            auditMode = row.AuditMode,
            confidence = row.Confidence,
            appliedOverride = row.Confidence >= 0.75,
            clipSimBefore = row.ClipSimBefore,
            clipSimAfter = simAfter,
            clipSimDelta = Math.Round(deltaSim, 4),
            driftBefore = row.DriftBefore,
            driftAfter = driftAfter,
            evidenceNotes = row.EvidenceNotes,
            verifiedUtc = row.VerifiedUtc,
        });
    }

    if (scored > 0)
    {
        double meanBefore = Math.Round(sumBefore / scored, 4);
        double meanAfter = Math.Round(sumAfter / scored, 4);
        Console.WriteLine($"[Summary] Mean CLIP similarity across {scored} landmarks: {meanBefore:F4} -> {meanAfter:F4} (delta={meanAfter - meanBefore:+0.0000;-0.0000})");

        var posture = await auditor.ProbeFleetPostureAsync(perception);
        string reportPath = Path.Combine(cacheRoot, "pilot-report.json");
        Directory.CreateDirectory(cacheRoot);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            generatedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            activeConfiguration = posture.ActiveConfiguration,
            liveVisionSeat = posture.LiveVisionSeat,
            perceptionDetail = posture.PerceptionDetail,
            totalLandmarks = scored,
            appliedOverrides = appliedCount,
            meanClipSimBefore = meanBefore,
            meanClipSimAfter = meanAfter,
            meanClipSimDelta = Math.Round(meanAfter - meanBefore, 4),
            items = reportItems,
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"[Report] Exported {reportPath}");
    }
    return 0;
}

Console.Error.WriteLine($"Unknown command: {cmd}");
return 1;

static Dictionary<string, CatalogBuildingInfo> LoadCatalogManifest(string catalogDir)
{
    string manifestPath = Path.Combine(catalogDir, "manifest.json");
    using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
    var dict = new Dictionary<string, CatalogBuildingInfo>(StringComparer.OrdinalIgnoreCase);
    string webRoot = Path.GetDirectoryName(Path.GetFullPath(catalogDir)) ?? ".";

    foreach (var b in doc.RootElement.GetProperty("buildings").EnumerateArray())
    {
        string id = b.GetProperty("id").GetString() ?? "";
        if (string.IsNullOrEmpty(id)) continue;
        var art = b.GetProperty("artifacts");
        string irRel = art.TryGetProperty("ir", out var irEl) ? (irEl.GetString() ?? "") : "";
        string thumbRel = art.TryGetProperty("thumb", out var thEl) ? (thEl.GetString() ?? $"catalog/{id}/thumb.png") : $"catalog/{id}/thumb.png";

        dict[id] = new CatalogBuildingInfo(
            Id: id,
            SurveyId: b.TryGetProperty("surveyId", out var s) ? (s.GetString() ?? "") : "",
            Title: b.TryGetProperty("title", out var t) ? (t.GetString() ?? id) : id,
            Subtitle: b.TryGetProperty("subtitle", out var sub) ? (sub.GetString() ?? "") : "",
            StateRegion: b.TryGetProperty("stateRegion", out var sr) ? (sr.GetString() ?? "USA") : "USA",
            Archetype: b.TryGetProperty("archetype", out var a) ? (a.GetString() ?? "standard") : "standard",
            RoofForm: b.TryGetProperty("roofForm", out var rf) ? (rf.GetString() ?? "gable") : "gable",
            PrimaryMaterial: b.TryGetProperty("primaryMaterial", out var pm) ? (pm.GetString() ?? "") : "",
            ThumbPath: Path.Combine(webRoot, thumbRel),
            IrPath: Path.Combine(webRoot, irRel),
            SourceUrl: b.TryGetProperty("sourceUrl", out var su) ? (su.GetString() ?? "") : "");
    }
    return dict;
}

static (string LowerMat, string UpperMat, string RoofMat) ReadIrMaterials(string irPath, string fallbackPrimary)
{
    string lower = fallbackPrimary.Split('/')[0].Trim();
    string upper = lower;
    string roof = "shingle";
    if (!File.Exists(irPath)) return (lower, upper, roof);
    try
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(irPath));
        if (!doc.RootElement.TryGetProperty("elements", out var els) || els.ValueKind != JsonValueKind.Array)
            return (lower, upper, roof);
        var lowerCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var upperCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var roofCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var el in els.EnumerateArray())
        {
            string role = el.TryGetProperty("role", out var rp) ? (rp.GetString() ?? "") : "";
            string mat = el.TryGetProperty("material", out var mp) ? (mp.GetString() ?? "") : "";
            int story = el.TryGetProperty("storyIndex", out var sp) ? sp.GetInt32() : 0;
            if (string.IsNullOrWhiteSpace(mat)) continue;
            if (role is ElementRole.ExteriorWall or ElementRole.Tower)
            {
                var target = story <= 0 ? lowerCounts : upperCounts;
                target[mat] = target.GetValueOrDefault(mat) + 1;
            }
            else if (role is ElementRole.RoofSlope or ElementRole.Dome)
            {
                roofCounts[mat] = roofCounts.GetValueOrDefault(mat) + 1;
            }
        }
        if (lowerCounts.Count > 0) lower = lowerCounts.OrderByDescending(kv => kv.Value).First().Key;
        upper = upperCounts.Count > 0 ? upperCounts.OrderByDescending(kv => kv.Value).First().Key : lower;
        if (roofCounts.Count > 0) roof = roofCounts.OrderByDescending(kv => kv.Value).First().Key;
    }
    catch
    {
        // Keep fallback
    }
    return (lower, upper, roof);
}
