using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ArchTwin.Adapters.Valheim;
using ArchTwin.Core;
using Microsoft.Data.Sqlite;

namespace ArchTwin.Cli;

internal sealed record HabsBenchEntry(string BuildingId, string Split, string Title, string PromptText);

internal sealed record CuratedBuildingSeed(
    string BuildingId,
    string SurveyId,
    string ShortTitle,
    string LocationSubtitle,
    string SheetCitation,
    string CompilationMethod,
    string SourceUrl,
    string License,
    string BuildingCategory,
    string StateRegion,
    string YearBuilt,
    string ComplexityTier,
    string Archetype,
    IReadOnlyList<string> KnownGeometryLimits,
    IReadOnlyList<EnvelopeObservation> Observations,
    string? RoofFormOverride = null,
    bool? HasPorticoOverride = null,
    int? DormerCountOverride = null,
    WingInput? WingOverride = null,
    string? LowerMatOverride = null,
    string? UpperMatOverride = null,
    string? RoofMatOverride = null,
    bool? HasPorchOverride = null,
    string? ChimneyOverride = null,
    string? SyntheticMetaText = null);

internal sealed record DiscoveryCandidateRow(
    string ItemId,
    string SurveyId,
    string Collection,
    string Title,
    string ShortTitle,
    string MatchTitle,
    string StateRegion,
    string YearBuilt,
    string SourceUrl,
    string Description,
    int SheetCount,
    int PriorityRank,
    string Seat,
    string Archetype,
    string Category,
    string RoofForm,
    string LowerMat,
    string UpperMat,
    string RoofMat,
    double WidthM,
    double DepthM,
    double EaveM,
    double RidgeM,
    string Complexity,
    string MissingPrimitivesJson);

internal sealed record WorldKitCandidateRow(
    string WorldKitKind,
    string ItemId,
    string SurveyId,
    string Collection,
    string Title,
    string DisplayTitle,
    string StateRegion,
    string YearBuilt,
    string SourceUrl,
    string Description,
    bool HasMeasuredDrawings,
    int SheetCount,
    int PhotoCount,
    string RuleMaterial,
    int PriorityRank);

internal sealed record WorldKitRule(
    string Kind,
    Regex IncludeRegex,
    Regex ExcludeRegex,
    Regex? BoostRegex);

internal sealed record VisualGroundingOverride(
    string ItemId,
    string PhotoSource,
    string AuditMode,
    string VlmSeat,
    string LowerMat,
    string UpperMat,
    string RoofMat,
    string DomeMat,
    double Confidence,
    string DaymarkPattern = "none",
    string AlbedoTintsJson = "{}",
    string ResolvedArchetype = "",
    string ResolvedRoofForm = "");

public static class HabsCatalogBuilder
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly Regex ArchitecturalBuildingWordRegex = new(
        @"\b(building|hall|house|hospital|church|fort|depot|mill|inn|castle|lodge|hotel|market|observatory|tower|capitol|courthouse|mission|cathedral|chapel|school|college|theatre|theater|bank|tavern|station|armory|arsenal|academy|institute|mansion|villa|plantation|cabin|barn|saloon|bathhouse|residence|store|magazin|gymnasium|clinic|opera)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex NonArchitecturalTitleRegex = new(
        @"early\s+iron\s+work|barrio\s+libre|main\s+street|streetscape|settlement\s+site|\bcorrals\b|\bboiler\b|russian-american\s+architecture|historic\s+district|ammunition\s+storage",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex DecorativeGateOrFenceRegex = new(
        @"\b(gates?|fences?|iron\s*work)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex AddressSegmentRegex = new(
        @"^\s*\d|\b(streets?|avenues?|roads?|highways?|routes?|boulevards?|lanes?|drives?|places?|count(?:y|ies)|squares?|vicinity|river|island|borough|census\s+area|park|way|mile|block|intersection|bounded\s+by|corner)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly HashSet<string> GenericWorldKitTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "suspension bridge", "fire tower", "grist mill", "pavilion", "charcoal kilns", "stone bridge",
    };

    private static readonly WorldKitRule[] WorldKitRules =
    [
        new("stone_arch_viaduct",
            CompileRx(@"\b(viaduct|aqueduct|arch\s+bridges?|stone\s+bridge|memorial\s+bridge)\b"),
            CompileRx(@"\b(house|residence|church|cottage|mansion|hotel|school|furnaces?|smelter|covered\s+bridge|suspension|bascule|swing\s+bridge|lift\s+bridge|roads?\s*&\s*bridges?|bridges?\s*&\s*aqueducts?)\b"),
            null),
        new("suspension_bridge",
            CompileRx(@"\b(suspension\s+bridge|brooklyn\s+bridge|tacoma\s+narrows\s+bridge)\b"),
            CompileRx(@"\b(house|residence|church|cottage|mansion|hotel|bridges\s*,\s*austin)\b"),
            CompileRx(@"\b(suspension\s+bridge|brooklyn\s+bridge)\b")),
        new("dam_and_lock",
            CompileRx(@"(\bdam\b|spillway|canal\s+lock|\block\s*(?:no\.?\s*\d+|\d+)|\blocks?\s*&\s*dam|waterworks|pumping\s+station|hydroelectric\s+(?:dam|plant))"),
            CompileRx(@"\b(house|residence|church|cottage|mansion|parkway|reservation|bridge|grist\s?mill|saw\s?mill|dry\s?dock|switchyard|transmission|circuit\s+breaker|circuits)\b"),
            CompileRx(@"(\bdam\b|waterworks|canal\s+lock|lock\s*&\s*dam)")),
        new("water_tower",
            CompileRx(@"\b(water\s+tower|water\s+tank|standpipe)\b"),
            CompileRx(@"\b(house|residence|church|cottage|mansion|ruins|pavilion)\b"),
            null),
        new("fire_lookout",
            CompileRx(@"\b(fire\s+tower|lookout\s+tower|fire\s+lookout|observation\s+tower|watchtower)\b"),
            CompileRx(@"\b(guard\s+house|house|residence|cottage|garage|shed|barn)\b"),
            CompileRx(@"\b(fire\s+tower|fire\s+lookout|lookout\s+tower)\b")),
        new("windmill",
            CompileRx(@"\bwindmill\b"),
            CompileRx(@"\b(house|residence|cottage|mansion|ruins|hotel|inn|tavern|restaurant)\b"),
            null),
        new("watermill_wheel",
            CompileRx(@"\b(grist\s?mill|water\s?mill|saw\s?mill)\b"),
            CompileRx(@"\b(town\s+of|hospital|house|residence|cottage|church|school|hotel|store|office|ruins|site)\b"),
            null),
        new("blast_furnace",
            CompileRx(@"\b(blast\s+furnaces?|iron\s+furnaces?|steel\s*&\s*iron\s+company\s+furnaces?|smelter|lime\s+kilns?|charcoal\s+kilns?|foundry)\b"),
            CompileRx(@"\b(icebreaker|circuit\s+breaker|bridge|blowing\s+engine\s+house|foundry\s+building|house|residence|ruins|hotel|school|church|pattern\s+shop|machine\s+shop|plant)\b"),
            CompileRx(@"\b(blast\s+furnaces?|iron\s+furnaces?|company\s+furnaces?|charcoal\s+kilns?)\b")),
        new("obelisk",
            CompileRx(@"\b(washington\s+monument|bunker\s+hill\s+monument|obelisk|[\w\.']+\s+monument)\b"),
            CompileRx(@"\b(national\s+monument|monument\s+(?:street|avenue|road|park|place|square)|monumental|church|house|residence|cottage|fort|chateau|chalet|lighthouse|tower|barn|cabin|tavern|mansion|estate|grave|housing|block|cemetery)\b"),
            CompileRx(@"\b(washington\s+monument|obelisk|dorchester\s+heights|ames\s+monument|bunker\s+hill)\b")),
        new("triumphal_arch",
            CompileRx(@"\b(memorial\s+arch|triumphal\s+arch|archway|gatehouse|gateway)\b"),
            CompileRx(@"\b(house|residence|chapel|church|hospital|borough|homestead|barn|counting\s+rooms|steps|shackle|uss\s|street|avenue|road)\b"),
            CompileRx(@"\b(memorial\s+arch|triumphal\s+arch|gateway|gatehouse)\b")),
        new("gazebo_pavilion",
            CompileRx(@"\b(gazebo|bandstand|band\s+shell|picnic\s+pavilion|park\s+pavilion|memorial\s+pavilion|chess\s+pavilion|pavilion)\b"),
            CompileRx(@"\b(university\s+of\s+virginia|hotel|livestock|judging|stoneman\s+house|watertower|water\s+tower|day\s+camp|house|residence|hospital|church|school|barns?)\b"),
            CompileRx(@"\b(gazebo|bandstand|band\s+shell|park\s+pavilion)\b")),
        new("pueblo_terraces",
            CompileRx(@"\b(pueblo\s+of\s+\w+|pueblo\s+bonito|\w+\s+pueblo|cliff\s+dwelling|montezuma\s+castle|\bkiva\b)\b"),
            CompileRx(@"\b(mission|church|chapel|convento|house|residence|school|hotel|agency|trading\s+post|parallel\s+wall\s+house)\b"),
            CompileRx(@"\b(pueblo\s+of\s+acoma|montezuma\s+castle|pueblo\s+bonito|pueblo\s+of\s+taos|cannonball\s+pueblo)\b")),
        new("historic_ship",
            CompileRx(@"\b(ship|schooner|steamboat|tugboat|steam\s+tug|ferryboat|vessel)\b"),
            CompileRx(@"\b(nuclear|church|bridge|canal|shop|chandler|house|residence|desert|bow,|museum|hotel|office|shipyard)\b"),
            CompileRx(@"\b(ship\s+balclutha|schooner|clipper\s+ship|falls\s+of\s+clyde)\b")),
        new("timber_pier",
            CompileRx(@"\b(municipal\s+pier|north\s+pier|south\s+pier|pier\s+no\.?\s*\d+|ferry\s+slips?|boathouse|wharf|dry\s?dock)\b"),
            CompileRx(@"\b(ship\s+|schooner|steamboat|tugboat|steam\s+tug|ferry\s+|lightship|vessel|cutter|skiff|uss\s|house|residence|courthouse|shop|warehouse|stores?|building|chandlery|club|works|engine\s+works|streets?|avenue|road|structural\s+shop|pump\s+house|naval\s+base|shipyard|barn)\b"),
            CompileRx(@"\b(municipal\s+pier|north\s+pier|pier\s+no\.|boathouse|ferry\s+slip)\b")),
        new("timber_trestle",
            CompileRx(@"\b(trestle|railroad\s+trestle|timber\s+trestle)\b"),
            CompileRx(@"\b(house|residence|church|cottage|mansion|water\s+tower|furnace|breaker)\b"),
            CompileRx(@"\b(mahoning\s+creek|linn\s+crossing|trestle\s+bridge|railroad\s+trestle)\b")),
        new("railroad_roundhouse",
            CompileRx(@"\b(roundhouse|turntable|locomotive\s+house|locomotive\s*&\s*machine\s+works)\b"),
            CompileRx(@"\b(fire\s+engine|firehouse|pumping\s+engine|blowing\s+engine|house\s*,|residence|church|cottage|school|hotel)\b"),
            CompileRx(@"\b(roundhouse|turntable)\b")),
        new("drawbridge",
            CompileRx(@"\b(drawbridge|bascule(\s+bridge)?|vertical[\s-]+lift\s+bridge|lift\s+bridge|swing\s+bridge)\b"),
            CompileRx(@"\b(house|residence|church|cottage|mansion|hotel|suspension)\b"),
            CompileRx(@"\b(bascule|drawbridge|lift\s+bridge)\b")),
        new("star_fort",
            CompileRx(@"\b(castillo\s+de\s+san|fort\s+(?:moultrie|adams|sumter|pulaski|mchenry|monroe|jefferson|pickens|clinch|macon|morgan|gaines|washington|delaware|niagara|ticonderoga|warren|independence|barrancas|marion)|star\s+fort)\b"),
            CompileRx(@"\b(house|residence|church|cottage|quarters|officers|hospital|chapel|lighthouse|cemetery|school|street|avenue|road)\b"),
            CompileRx(@"\b(castillo\s+de\s+san\s+marcos|castillo\s+de\s+san\s+felipe|fort\s+(?:moultrie|adams|sumter|pulaski|mchenry|jefferson))\b")),
        new("mine_headframe",
            CompileRx(@"\b(headframe|head\s+frame|coal\s+breaker|central\s+breaker|colliery|mine\s+shaft|hoist\s+house|tipple)\b"),
            CompileRx(@"\b(icebreaker|circuit\s+breaker|house\s*,|residence|church|cottage|hotel|school|store|office|ruins|site)\b"),
            CompileRx(@"\b(headframe|huber\s+coal\s+breaker|central\s+breaker|colliery)\b")),
        new("radar_observatory",
            CompileRx(@"\b(rocket\s+engine\s+testing|missile\s+(?:range|battery|site|launch)|launch\s+(?:complex|pad)|radar\s+(?:station|tower|site|dome)|boswell\s+observatory|astronomical\s+observatory)\b"),
            CompileRx(@"\b(house|residence|church|cottage|hotel|school|street|avenue|road|quarters|barracks)\b"),
            CompileRx(@"\b(rocket\s+engine\s+testing|white\s+sands|nike\s+hercules|launch\s+complex|boswell\s+observatory|radar)\b")),
    ];

    private static Regex CompileRx(string pattern) =>
        new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ArcadeTitleRegex = new(
        @"\b(market|hotel|inn|hall|bathhouse|depot|institute|lodge|bank|theater|theatre|opera|mission)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex DoubleTierTitleRegex = new(
        @"\b(hotel|hall|institute|house|mansion|tavern|inn)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex BatteredTitleRegex = new(
        @"\b(castle|fort|mission|pueblo|adobe|canyon|lodge|inn|tower|arsenal|barracks|ruins)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ButtressTitleRegex = new(
        @"\b(mission|castle|fort|adobe|arsenal|tower)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex CruciformTitleRegex = new(
        @"\b(church|cathedral|chapel|mission|basilica)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex FortBastionTitleRegex = new(
        @"\b(fort|arsenal|armory|bastion|citadel|barracks|magazine)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex OrthodoxOrMissionRegex = new(
        @"\b(orthodox|cathedral|mission|basilica)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ObservatoryTitleRegex = new(
        @"\b(observatory|pluto\s+dome|clark\s+dome)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex LighthouseOrTowerTitleRegex = new(
        @"\b(lighthouse|water\s+tower|watchtower|beacon)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex CourthouseOrCapitolRegex = new(
        @"\b(courthouse|court\s+house|capitol)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex GrandPorticoTitleRegex = new(
        @"\b(plantation|capitol|courthouse|court\s+house|academy|college|university|mansion|villa|white\s+house|hospital|theatre|theater)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Dictionary<string, string> UnimplementedPrimitiveNotes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["industrial_machinery"] = "Interior industrial machinery and mechanical equipment omitted (industrial_machinery)",
        ["truss_web"] = "Open structural iron/timber truss web members simplified to envelope solids (truss_web)",
        ["spiral_interior"] = "Spiral staircases and complex interior circulation approximated as straight treads (spiral_interior)",
        ["cantilever_deck"] = "Cantilevered overhanging decks and balconies simplified (cantilever_deck)",
        ["curved_mansard"] = "Concave/convex bell-cast mansard curvature approximated as straight frustum slopes (curved_mansard)",
        ["onion_or_ribbed_dome"] = "Onion-bulb or ribbed dome profile approximated as smooth hemispherical dome (onion_or_ribbed_dome)",
        ["polygon_wall_loop"] = "Irregular non-orthogonal or multi-wing perimeter wall loops approximated as primary envelope (polygon_wall_loop)",
    };

    public static int BuildCatalog(
        string benchPackPath,
        string outputCatalogDir,
        string? classifiedPackPath = null,
        string? discoveryDbPath = null,
        int discoveryMax = 60,
        int worldKitMax = 65)
    {
        var packEntries = LoadBenchPack(benchPackPath);
        Directory.CreateDirectory(outputCatalogDir);
        string compiledUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        var seeds = BuildCuratedSeeds();
        var visualOverrides = LoadVisualOverrides(discoveryDbPath, minConfidence: 0.75);
        if (visualOverrides.Count > 0)
            Console.WriteLine($"[Catalog] Loaded {visualOverrides.Count} verified visual_grounding overrides (confidence >= 0.75) from {discoveryDbPath}");
        var manifestEntries = new List<object>();
        var compiledIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenShortTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int totalCompiled = 0;
        int totalWatertight = 0;

        Console.WriteLine($"[Catalog] Compiling {seeds.Count} curated measured-fit HABS landmarks...");
        foreach (var seed in seeds)
        {
            packEntries.TryGetValue(seed.BuildingId, out var bench);
            string metaText = bench is not null ? ExtractMetaSection(bench.PromptText) : (seed.SyntheticMetaText ?? seed.ShortTitle);
            string ocrText = bench is not null ? ExtractOcrSection(bench.PromptText) : "";

            var solved = RelationalEnvelopeSolver.Solve(seed.BuildingId, seed.Observations, maxReconciliationMeters: 0.025);
            if (!string.Equals(solved.Status, "SOLVED", StringComparison.Ordinal))
                throw new InvalidOperationException($"Building '{seed.BuildingId}' failed solver gate: {solved.Status} ({solved.Reason})");

            var det = ArchitecturalDetailExtractor.ExtractFromText(metaText, ocrText, solved.WidthM, solved.DepthM, solved.EaveHeightM);
            var form = ArchitecturalFormExtractor.ExtractFromText(metaText, ocrText, solved.WidthM, solved.DepthM, solved.EaveHeightM, det.LowerWallMaterial);

            string lowerMat = seed.LowerMatOverride ?? (form.UseLogWalls && det.LowerWallMaterial == MaterialClass.Timber ? MaterialClass.Log : det.LowerWallMaterial);
            string upperMat = seed.UpperMatOverride ?? (form.UseLogWalls && det.UpperWallMaterial == MaterialClass.Timber ? MaterialClass.Log : det.UpperWallMaterial);
            string roofMat = seed.RoofMatOverride ?? det.RoofMaterial;
            string roofForm = seed.RoofFormOverride ?? form.RoofForm;
            bool hasPortico = seed.HasPorticoOverride ?? form.HasPortico;
            bool hasPorch = seed.HasPorchOverride ?? det.HasPorch;
            int dormers = seed.DormerCountOverride ?? form.DormerCount;
            var wing = seed.WingOverride ?? form.SecondaryWing;
            string? chimney = seed.ChimneyOverride ?? det.ChimneySide;

            var openings = ArchitecturalDetailExtractor.BuildRhythmicOpenings(solved.WidthM, solved.DepthM, det.FrontWindowBays);
            var evidenceTags = det.GroundedEvidence.Concat(form.GroundedFormEvidence).Distinct(StringComparer.Ordinal).ToList();

            var provenance = new ProvenanceReceipt(
                Archive: "LoC HABS",
                SurveyId: seed.SurveyId,
                BuildingId: seed.BuildingId,
                SourceUrl: seed.SourceUrl,
                License: seed.License,
                SheetCitation: seed.SheetCitation,
                ReconciliationMaxDeltaMm: solved.MaxReconciliationMm,
                ReconciliationGateMm: 25.0,
                SolverStatus: solved.Status,
                CompilationMethod: seed.CompilationMethod,
                EvidenceTags: evidenceTags,
                CompiledAtUtc: compiledUtc);

            string seedState = NormalizeStateRegion(seed.StateRegion);
            var extSpec = new ExtravagantFeatureSpec(
                Archetype: seed.Archetype,
                HasWarmInteriorLighting: true,
                BuildingCategory: seed.BuildingCategory,
                StateRegion: seedState,
                YearBuilt: seed.YearBuilt,
                ComplexityTier: seed.ComplexityTier,
                KnownGeometryLimits: seed.KnownGeometryLimits);

            var footprint = new MassingFootprintInput(
                BuildingId: seed.BuildingId,
                Title: seed.ShortTitle,
                Subtitle: seed.LocationSubtitle,
                WidthM: solved.WidthM,
                DepthM: solved.DepthM,
                EaveHeightM: solved.EaveHeightM,
                RidgeHeightM: solved.RidgeHeightM,
                RidgeAxis: solved.WidthM >= solved.DepthM ? "x" : "z",
                RoofForm: roofForm,
                LowerWallMaterial: lowerMat,
                UpperWallMaterial: upperMat,
                RoofMaterial: roofMat,
                HasFoundationPlinth: det.HasFoundationPlinth || lowerMat is MaterialClass.Timber or MaterialClass.Log,
                HasPorch: hasPorch,
                HasPortico: hasPortico,
                ChimneySide: chimney,
                DormerCount: dormers,
                IncludeInterior: true,
                Openings: openings,
                SecondaryWing: wing,
                Provenance: provenance,
                Extravagant: extSpec);

            footprint = ApplyVisualOverride(footprint, visualOverrides);
            var entry = CompileAndExportOne(
                footprint,
                outputCatalogDir,
                displayRoofForm: roofForm,
                category: seed.BuildingCategory,
                stateRegion: seedState,
                yearBuilt: seed.YearBuilt,
                complexityTier: seed.ComplexityTier,
                archetype: seed.Archetype,
                knownGeometryLimits: seed.KnownGeometryLimits,
                classifierSeat: "measured-habs-ocr");
            manifestEntries.Add(entry);
            compiledIds.Add(seed.BuildingId);
            seenShortTitles.Add(NormalizeTitleKey(seed.ShortTitle));
            totalCompiled++;
            totalWatertight++;
        }

        if (!string.IsNullOrWhiteSpace(classifiedPackPath) && File.Exists(classifiedPackPath))
        {
            var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var classified = JsonSerializer.Deserialize<ClassifiedLocPack>(File.ReadAllText(classifiedPackPath), jsonOpts)
                ?? throw new InvalidDataException($"Failed to parse classified pack {classifiedPackPath}");

            Console.WriteLine($"[Catalog] Compiling {classified.Buildings.Count} local-GPU-classified LoC extravagant structures...");
            foreach (var c in classified.Buildings)
            {
                string clsArch = string.IsNullOrWhiteSpace(c.Archetype) ? "standard" : c.Archetype.Trim().ToLowerInvariant();
                bool isCoveredBridge = clsArch == "covered_bridge";
                bool isLighthouse = clsArch == "lighthouse";
                bool isPolygonal = clsArch is "octagon_house" or "round_barn";
                bool includeInterior = !isCoveredBridge && !isLighthouse;

                // Normalize covered bridge span onto X axis so abutments & trusses run lengthwise
                double bw = c.WidthM;
                double bd = c.DepthM;
                if (isCoveredBridge && bw < bd)
                    (bw, bd) = (bd, bw);

                string clsTitle = $"{c.ShortTitle} {c.Title}";
                bool isFortClassified = clsArch == "fort"
                    || (clsArch == "fort_mill" && FortBastionTitleRegex.IsMatch(clsTitle));
                bool isChurchClassified = clsArch == "church"
                    || (!isPolygonal && CruciformTitleRegex.IsMatch(clsTitle));

                bool clsHasFortBastion = !isPolygonal && !isCoveredBridge && !isLighthouse && isFortClassified;
                bool clsHasCruciformPlan = !isPolygonal && !isCoveredBridge && !isLighthouse && !clsHasFortBastion
                    && isChurchClassified && bw >= 14.0;
                bool clsHasBatteredGrade = !isCoveredBridge && !isLighthouse
                    && (isFortClassified
                        || clsArch == "fort_mill"
                        || (string.Equals(c.LowerWallMaterial, MaterialClass.Stone, StringComparison.OrdinalIgnoreCase) && isChurchClassified));
                bool clsHasCornerButtresses = clsHasBatteredGrade && !isPolygonal && (isFortClassified || isChurchClassified);
                bool clsHasOrnateArcade = !isPolygonal && !isCoveredBridge && !isLighthouse && !clsHasFortBastion
                    && !c.HasPortico && !c.HasWrapPorch && bw >= 14.0
                    && !isChurchClassified
                    && (clsArch is "courthouse" or "grand_estate" or "mansard_mansion")
                    && !clsTitle.Contains("barn", StringComparison.OrdinalIgnoreCase)
                    && !clsTitle.Contains("cottage", StringComparison.OrdinalIgnoreCase);
                int clsArcadeBays = Math.Clamp((int)Math.Round(bw / 3.8), 3, 7);
                bool clsDoubleTierArcade = clsHasOrnateArcade && c.EaveHeightM >= 6.4;

                string compilerRoofForm = c.IsMansardRoof || string.Equals(c.RoofForm, "mansard", StringComparison.OrdinalIgnoreCase)
                    ? "hip"
                    : c.RoofForm;
                string displayRoofForm = c.IsMansardRoof ? "mansard" : c.RoofForm;

                int frontBays = isCoveredBridge ? 0 : Math.Clamp((int)Math.Round(bw / 3.4), 2, 7);
                var openings = frontBays > 0
                    ? ArchitecturalDetailExtractor.BuildRhythmicOpenings(bw, bd, frontBays)
                    : [];

                WingInput? primaryWing = c.HasWing && !isCoveredBridge && !isLighthouse && !clsHasCruciformPlan && !clsHasFortBastion && !isPolygonal
                    ? new WingInput(
                        Side: c.WingSide,
                        WidthM: Math.Round(Math.Clamp(bw * 0.36, 3.2, 7.2), 2),
                        DepthM: Math.Round(Math.Clamp(bd * 0.48, 3.2, 6.2), 2),
                        EaveHeightM: Math.Round(Math.Clamp(c.EaveHeightM * 0.75, 2.6, Math.Max(2.6, c.EaveHeightM - 0.4)), 2),
                        WallMaterial: c.LowerWallMaterial,
                        RoofMode: "gable")
                    : null;

                WingInput? secondWing = null;
                if (primaryWing is not null && bw >= 18.0 && clsArch is "courthouse" or "grand_estate" or "mansard_mansion")
                {
                    string oppSide = primaryWing.Side switch { "east" => "west", "west" => "east", _ => "west" };
                    secondWing = primaryWing with { Side = oppSide };
                }

                string archive = c.SurveyId.StartsWith("HAER", StringComparison.OrdinalIgnoreCase)
                    ? "LoC HAER"
                    : c.SurveyId.StartsWith("HALS", StringComparison.OrdinalIgnoreCase)
                        ? "LoC HALS"
                        : "LoC HABS";
                string sheetCitation = string.IsNullOrWhiteSpace(c.Description)
                    ? $"LoC {c.SurveyId} · Archival Record"
                    : $"LoC {c.SurveyId} · {c.Description}";

                string clsState = NormalizeStateRegion(c.StateRegion);
                var provenance = new ProvenanceReceipt(
                    Archive: archive,
                    SurveyId: c.SurveyId,
                    BuildingId: c.Id,
                    SourceUrl: c.SourceUrl,
                    License: "Public Domain (Library of Congress HABS/HAER/HALS)",
                    SheetCitation: sheetCitation,
                    ReconciliationMaxDeltaMm: 0.0,
                    ReconciliationGateMm: 25.0,
                    SolverStatus: "PARAMETRIC_ESTIMATE",
                    CompilationMethod: "parametric-habs",
                    EvidenceTags: [clsArch, c.BuildingCategory, clsState, $"gpu:{c.ClassifierSeat}"],
                    CompiledAtUtc: compiledUtc);

                var extSpec = new ExtravagantFeatureSpec(
                    Archetype: clsArch,
                    HasTower: c.HasTower,
                    TowerRadiusM: c.TowerRadiusM,
                    TowerHeightM: c.TowerHeightM,
                    TowerSides: c.TowerSides,
                    TowerPosition: c.TowerPosition,
                    HasDome: c.HasDome,
                    DomeRadiusM: c.DomeRadiusM,
                    DomeHeightM: c.DomeHeightM,
                    DomeMaterial: c.DomeMaterial,
                    HasCupola: c.HasCupola,
                    HasSpire: c.HasSpire,
                    SpireHeightM: c.SpireHeightM,
                    HasWrapPorch: c.HasWrapPorch,
                    IsMansardRoof: c.IsMansardRoof,
                    BayWindowCount: clsHasOrnateArcade ? 0 : c.BayWindowCount,
                    SecondWing: secondWing,
                    HasWarmInteriorLighting: !isCoveredBridge,
                    BuildingCategory: c.BuildingCategory,
                    StateRegion: clsState,
                    YearBuilt: c.YearBuilt,
                    ComplexityTier: c.ComplexityTier,
                    KnownGeometryLimits: c.KnownGeometryLimits,
                    HasOrnateArcade: clsHasOrnateArcade,
                    ArcadeBays: clsArcadeBays,
                    IsDoubleTierArcade: clsDoubleTierArcade,
                    HasBatteredGrade: clsHasBatteredGrade,
                    HasCornerButtresses: clsHasCornerButtresses,
                    HasCruciformPlan: clsHasCruciformPlan,
                    HasFortBastion: clsHasFortBastion);

                var footprint = new MassingFootprintInput(
                    BuildingId: c.Id,
                    Title: c.ShortTitle,
                    Subtitle: c.Subtitle,
                    WidthM: bw,
                    DepthM: bd,
                    EaveHeightM: c.EaveHeightM,
                    RidgeHeightM: c.RidgeHeightM,
                    RidgeAxis: bw >= bd ? "x" : "z",
                    RoofForm: compilerRoofForm,
                    LowerWallMaterial: c.LowerWallMaterial,
                    UpperWallMaterial: c.UpperWallMaterial,
                    RoofMaterial: c.RoofMaterial,
                    HasFoundationPlinth: !isCoveredBridge,
                    HasPorch: c.HasPorch && !c.HasWrapPorch && !c.HasPortico && !clsHasOrnateArcade && !isCoveredBridge,
                    HasPortico: c.HasPortico && !clsHasOrnateArcade && !isCoveredBridge,
                    ChimneySide: isCoveredBridge || isLighthouse ? null : c.ChimneySide,
                    DormerCount: isCoveredBridge || isLighthouse ? 0 : c.DormerCount,
                    IncludeInterior: includeInterior,
                    Openings: openings,
                    SecondaryWing: primaryWing,
                    Provenance: provenance,
                    Extravagant: extSpec);

                footprint = ApplyVisualOverride(footprint, visualOverrides);
                var entry = CompileAndExportOne(
                    footprint,
                    outputCatalogDir,
                    displayRoofForm: displayRoofForm,
                    category: c.BuildingCategory,
                    stateRegion: clsState,
                    yearBuilt: c.YearBuilt,
                    complexityTier: c.ComplexityTier,
                    archetype: clsArch,
                    knownGeometryLimits: c.KnownGeometryLimits,
                    classifierSeat: c.ClassifierSeat);
                manifestEntries.Add(entry);
                compiledIds.Add(c.Id);
                seenShortTitles.Add(NormalizeTitleKey(c.ShortTitle));
                totalCompiled++;
                totalWatertight++;
            }
        }

        if (!string.IsNullOrWhiteSpace(discoveryDbPath) && worldKitMax > 0 && File.Exists(discoveryDbPath))
        {
            var selectedWorldKits = SelectWorldKitCandidates(discoveryDbPath, worldKitMax, compiledIds, seenShortTitles);
            Console.WriteLine($"[Catalog] Compiling {selectedWorldKits.Count} World-Builder Kit structures mined from {discoveryDbPath}...");
            foreach (var row in selectedWorldKits)
            {
                var (footprint, displayRoofForm, knownLimits) = BuildWorldKitFootprint(row, compiledUtc);
                var entry = CompileAndExportOne(
                    footprint,
                    outputCatalogDir,
                    displayRoofForm: displayRoofForm,
                    category: "World Props",
                    stateRegion: NormalizeStateRegion(row.StateRegion),
                    yearBuilt: row.YearBuilt.Trim(),
                    complexityTier: "World Kit",
                    archetype: row.WorldKitKind,
                    knownGeometryLimits: knownLimits,
                    classifierSeat: "loc-world-kit-miner");
                manifestEntries.Add(entry);
                compiledIds.Add(row.ItemId);
                seenShortTitles.Add(NormalizeTitleKey(row.DisplayTitle));
                totalCompiled++;
                totalWatertight++;
            }
        }

        if (!string.IsNullOrWhiteSpace(discoveryDbPath) && discoveryMax > 0 && File.Exists(discoveryDbPath))
        {
            var selectedDiscovery = SelectDiscoveryCandidates(discoveryDbPath, discoveryMax, compiledIds, seenShortTitles);
            Console.WriteLine($"[Catalog] Compiling {selectedDiscovery.Count} newly discovered measured-drawing LoC landmarks from {discoveryDbPath}...");
            foreach (var row in selectedDiscovery)
            {
                var (effectiveRow, archLocked, roofLocked) = ApplyVisualDiscoveryHints(row, visualOverrides);
                var (footprint, displayRoofForm, knownLimits) = BuildDiscoveryFootprint(effectiveRow, compiledUtc, archLocked, roofLocked);
                footprint = ApplyVisualOverride(footprint, visualOverrides);
                var entry = CompileAndExportOne(
                    footprint,
                    outputCatalogDir,
                    displayRoofForm: displayRoofForm,
                    category: effectiveRow.Category,
                    stateRegion: NormalizeStateRegion(effectiveRow.StateRegion),
                    yearBuilt: effectiveRow.YearBuilt.Trim(),
                    complexityTier: string.IsNullOrWhiteSpace(effectiveRow.Complexity) ? "Standard" : effectiveRow.Complexity.Trim(),
                    archetype: effectiveRow.Archetype,
                    knownGeometryLimits: knownLimits,
                    classifierSeat: string.IsNullOrWhiteSpace(effectiveRow.Seat) ? "loc-discovery-db" : effectiveRow.Seat.Trim());
                manifestEntries.Add(entry);
                compiledIds.Add(row.ItemId);
                seenShortTitles.Add(NormalizeTitleKey(row.ShortTitle));
                totalCompiled++;
                totalWatertight++;
            }
        }

        // Remove stale non-LoC fixture directory if present
        string staleFixture = Path.Combine(outputCatalogDir, "hip-portico-manor");
        if (Directory.Exists(staleFixture))
            Directory.Delete(staleFixture, recursive: true);

        var manifest = new
        {
            schema = "ArchTwinCatalog.v1",
            generatedAtUtc = compiledUtc,
            totalBuildings = manifestEntries.Count,
            watertightCount = totalWatertight,
            buildings = manifestEntries,
        };
        string manifestPath = Path.Combine(outputCatalogDir, "manifest.json");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }), Utf8NoBom);
        Console.WriteLine($"Catalog written: {manifestPath} ({totalWatertight}/{totalCompiled} buildings 100% WATERTIGHT)");
        return 0;
    }

    private static List<DiscoveryCandidateRow> SelectDiscoveryCandidates(
        string discoveryDbPath,
        int discoveryMax,
        HashSet<string> existingIds,
        HashSet<string> existingTitleKeys)
    {
        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = discoveryDbPath,
            Mode = SqliteOpenMode.ReadOnly,
        };
        using var conn = new SqliteConnection(csb.ToString());
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                i.item_id,
                i.survey_id,
                i.collection,
                i.title,
                i.state_region,
                i.year_built,
                i.source_url,
                i.description,
                i.sheet_count,
                i.priority_rank,
                f.seat,
                f.archetype,
                f.category,
                f.roof_form,
                f.lower_mat,
                f.upper_mat,
                f.roof_mat,
                f.width_m,
                f.depth_m,
                f.eave_m,
                f.ridge_m,
                f.complexity,
                f.missing_primitives_json
            FROM loc_items i
            JOIN fleet_specs f ON f.item_id = i.item_id
            WHERE i.has_measured_drawings = 1 AND i.is_non_structure = 0
            ORDER BY CASE WHEN f.complexity = 'Extravagant' THEN 0 WHEN f.complexity = 'Compound' THEN 1 ELSE 2 END, i.priority_rank ASC
            """;

        var candidates = new List<DiscoveryCandidateRow>();
        var localSeenIds = new HashSet<string>(existingIds, StringComparer.OrdinalIgnoreCase);
        var localSeenTitles = new HashSet<string>(existingTitleKeys, StringComparer.OrdinalIgnoreCase);

        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                string itemId = reader.IsDBNull(0) ? "" : reader.GetString(0).Trim();
                if (string.IsNullOrWhiteSpace(itemId) || localSeenIds.Contains(itemId))
                    continue;

                string fullTitle = reader.IsDBNull(3) ? "" : reader.GetString(3).Trim();
                string shortTitle = ExtractCleanShortTitle(fullTitle);
                if (string.IsNullOrWhiteSpace(shortTitle) || IsNonArchitecturalTitle(shortTitle))
                    continue;

                string titleKey = NormalizeTitleKey(shortTitle);
                if (string.IsNullOrWhiteSpace(titleKey) || localSeenTitles.Contains(titleKey))
                    continue;

                string matchTitle = BuildMatchTitle(fullTitle, shortTitle);
                localSeenIds.Add(itemId);
                localSeenTitles.Add(titleKey);

                candidates.Add(new DiscoveryCandidateRow(
                    ItemId: itemId,
                    SurveyId: reader.IsDBNull(1) ? "" : reader.GetString(1).Trim(),
                    Collection: reader.IsDBNull(2) ? "HABS" : reader.GetString(2).Trim(),
                    Title: fullTitle,
                    ShortTitle: shortTitle,
                    MatchTitle: matchTitle,
                    StateRegion: NormalizeStateRegion(reader.IsDBNull(4) ? "USA" : reader.GetString(4)),
                    YearBuilt: reader.IsDBNull(5) ? "" : reader.GetString(5).Trim(),
                    SourceUrl: reader.IsDBNull(6) ? "" : reader.GetString(6).Trim(),
                    Description: reader.IsDBNull(7) ? "" : reader.GetString(7).Trim(),
                    SheetCount: reader.IsDBNull(8) ? 0 : reader.GetInt32(8),
                    PriorityRank: reader.IsDBNull(9) ? int.MaxValue : reader.GetInt32(9),
                    Seat: reader.IsDBNull(10) ? "" : reader.GetString(10).Trim(),
                    Archetype: reader.IsDBNull(11) ? "standard" : reader.GetString(11).Trim().ToLowerInvariant(),
                    Category: reader.IsDBNull(12) ? "Civic & Domes" : reader.GetString(12).Trim(),
                    RoofForm: reader.IsDBNull(13) ? "gable" : reader.GetString(13).Trim().ToLowerInvariant(),
                    LowerMat: reader.IsDBNull(14) ? MaterialClass.Stone : reader.GetString(14).Trim().ToLowerInvariant(),
                    UpperMat: reader.IsDBNull(15) ? MaterialClass.Timber : reader.GetString(15).Trim().ToLowerInvariant(),
                    RoofMat: reader.IsDBNull(16) ? MaterialClass.Shingle : reader.GetString(16).Trim().ToLowerInvariant(),
                    WidthM: reader.IsDBNull(17) ? 16.0 : reader.GetDouble(17),
                    DepthM: reader.IsDBNull(18) ? 12.0 : reader.GetDouble(18),
                    EaveM: reader.IsDBNull(19) ? 5.5 : reader.GetDouble(19),
                    RidgeM: reader.IsDBNull(20) ? 8.0 : reader.GetDouble(20),
                    Complexity: reader.IsDBNull(21) ? "Standard" : reader.GetString(21).Trim(),
                    MissingPrimitivesJson: reader.IsDBNull(22) ? "[]" : reader.GetString(22)));
            }
        }

        // Balanced archetype diversity selection up to discoveryMax:
        // cap standard/cabin/rowhouse so Missions, Forts, Civic Halls, Grand Estates, Depots, Mills,
        // Observatories, Octagon Houses, Churches, and Lodges dominate.
        double scale = Math.Max(1.0, discoveryMax / 60.0);
        int Scaled(int baseQuota) => Math.Max(1, (int)Math.Round(baseQuota * scale));

        var pass1Caps = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["church"] = Scaled(9),
            ["civic_hall"] = Scaled(9),
            ["grand_estate"] = Scaled(9),
            ["courthouse"] = Scaled(7),
            ["fort"] = Scaled(6),
            ["octagon_house"] = Scaled(5),
            ["railroad_depot"] = Scaled(4),
            ["industrial_mill"] = Scaled(3),
            ["barn"] = Scaled(3),
            ["round_barn"] = Scaled(2),
            ["victorian_turret"] = Scaled(2),
            ["mansard_mansion"] = Scaled(2),
            ["lighthouse"] = Scaled(2),
            ["covered_bridge"] = Scaled(3),
            ["truss_bridge"] = Scaled(6),
        };
        int plainCapPass1 = Math.Min(4, Math.Max(1, discoveryMax / 15));
        int plainCapHard = Math.Min(10, Math.Max(1, discoveryMax / 6));

        var selected = new List<DiscoveryCandidateRow>(Math.Min(discoveryMax, candidates.Count));
        var selectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var archCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var coveredStates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int plainCount = 0;

        // Pass 0: Guarantee broad nationwide state representation (top iconic non-plain landmark per state first!)
        foreach (var c in candidates)
        {
            if (selected.Count >= discoveryMax) break;
            if (string.IsNullOrWhiteSpace(c.StateRegion) || c.StateRegion.Equals("USA", StringComparison.OrdinalIgnoreCase)) continue;
            if (coveredStates.Contains(c.StateRegion)) continue;
            bool isPlain = c.Archetype is "cabin" or "standard" or "rowhouse";
            if (isPlain) continue;
            coveredStates.Add(c.StateRegion);
            archCounts[c.Archetype] = archCounts.GetValueOrDefault(c.Archetype) + 1;
            selected.Add(c);
            selectedIds.Add(c.ItemId);
        }

        // Pass 1: diversity-capped priority scan
        foreach (var c in candidates)
        {
            if (selected.Count >= discoveryMax) break;
            if (selectedIds.Contains(c.ItemId)) continue;
            bool isPlain = c.Archetype is "cabin" or "standard" or "rowhouse";
            if (isPlain)
            {
                if (plainCount >= plainCapPass1) continue;
                plainCount++;
            }
            else
            {
                int cap = pass1Caps.TryGetValue(c.Archetype, out int quota) ? quota : Scaled(4);
                int cur = archCounts.GetValueOrDefault(c.Archetype);
                if (cur >= cap) continue;
                archCounts[c.Archetype] = cur + 1;
            }
            selected.Add(c);
            selectedIds.Add(c.ItemId);
        }

        // Pass 2: backfill non-plain showcase buildings first, then plain up to hard cap
        if (selected.Count < discoveryMax)
        {
            foreach (var c in candidates)
            {
                if (selected.Count >= discoveryMax) break;
                if (selectedIds.Contains(c.ItemId)) continue;
                bool isPlain = c.Archetype is "cabin" or "standard" or "rowhouse";
                if (isPlain && plainCount >= plainCapHard) continue;
                if (isPlain) plainCount++;
                selected.Add(c);
                selectedIds.Add(c.ItemId);
            }
        }

        // Pass 3: only if caller requested more than all non-plain + capped plain items available
        if (selected.Count < discoveryMax)
        {
            foreach (var c in candidates)
            {
                if (selected.Count >= discoveryMax) break;
                if (selectedIds.Contains(c.ItemId)) continue;
                selected.Add(c);
                selectedIds.Add(c.ItemId);
            }
        }

        return selected;
    }

    private static (MassingFootprintInput Footprint, string DisplayRoofForm, IReadOnlyList<string> KnownLimits) BuildDiscoveryFootprint(
        DiscoveryCandidateRow row,
        string compiledUtc,
        bool archetypeLockedByVision = false,
        bool roofLockedByVision = false)
    {
        string arch = string.IsNullOrWhiteSpace(row.Archetype) ? "standard" : row.Archetype.Trim().ToLowerInvariant();
        string matchTitle = row.MatchTitle;

        bool isPolygonal = arch is "octagon_house" or "round_barn";
        bool isCoveredBridge = arch == "covered_bridge";
        bool isOpenTrussBridge = arch == "truss_bridge"
            || (!archetypeLockedByVision && !isCoveredBridge && matchTitle.Contains("bridge", StringComparison.OrdinalIgnoreCase) && !matchTitle.Contains("house", StringComparison.OrdinalIgnoreCase) && !matchTitle.Contains("church", StringComparison.OrdinalIgnoreCase));
        bool isAnyBridge = isCoveredBridge || isOpenTrussBridge;
        bool isLighthouse = !isAnyBridge && (arch == "lighthouse" || (!archetypeLockedByVision && LighthouseOrTowerTitleRegex.IsMatch(matchTitle)));
        bool isObservatory = !archetypeLockedByVision && ObservatoryTitleRegex.IsMatch(matchTitle);
        bool isChurchTitle = !archetypeLockedByVision && CruciformTitleRegex.IsMatch(matchTitle);
        bool isOrthodox = (matchTitle.Contains("orthodox", StringComparison.OrdinalIgnoreCase)
            || matchTitle.Contains("russian", StringComparison.OrdinalIgnoreCase)
            || (NormalizeStateRegion(row.StateRegion) == "Alaska" && matchTitle.Contains("cathedral", StringComparison.OrdinalIgnoreCase))) && arch == "church";
        bool isOrthodoxOrMission = !roofLockedByVision && OrthodoxOrMissionRegex.IsMatch(matchTitle);
        bool isCourthouse = arch == "courthouse" || (!archetypeLockedByVision && CourthouseOrCapitolRegex.IsMatch(matchTitle));
        bool isVictorian = arch == "victorian_turret";
        bool isMansard = arch == "mansard_mansion" || string.Equals(row.RoofForm, "mansard", StringComparison.OrdinalIgnoreCase);

        double rawW = double.IsFinite(row.WidthM) ? row.WidthM : 16.0;
        double rawD = double.IsFinite(row.DepthM) ? row.DepthM : 12.0;
        double rawE = double.IsFinite(row.EaveM) ? row.EaveM : 5.5;
        double rawR = double.IsFinite(row.RidgeM) ? row.RidgeM : rawE + 2.2;

        double w = Math.Clamp(rawW, isOpenTrussBridge ? 18.0 : 7.5, 36.0);
        double d = Math.Clamp(rawD, isOpenTrussBridge ? 5.6 : 6.5, isOpenTrussBridge ? 9.5 : 26.0);
        if (isAnyBridge && w < d)
            (w, d) = (d, w);
        double eave = Math.Clamp(rawE, isOpenTrussBridge ? 4.8 : 3.4, isOpenTrussBridge ? 7.2 : 11.5);
        double ridge = Math.Clamp(Math.Max(rawR, eave + 1.4), eave + 1.2, eave + 5.8);

        string lowerMat = SanitizeWallMaterial(row.LowerMat, MaterialClass.Stone);
        string upperMat = SanitizeWallMaterial(row.UpperMat, lowerMat);
        string roofMat = SanitizeRoofMaterial(row.RoofMat);

        var rawTags = ParseStringArray(row.MissingPrimitivesJson);
        var tagSet = new HashSet<string>(rawTags, StringComparer.OrdinalIgnoreCase);

        // 1. Fort bastions, battered grades, corner buttresses, cruciform plans
        bool hasFortBastion = !isPolygonal && !isAnyBridge && !isLighthouse
            && (arch == "fort" || (!archetypeLockedByVision && FortBastionTitleRegex.IsMatch(matchTitle)));
        bool hasBatteredGrade = !isAnyBridge && !isLighthouse
            && (tagSet.Contains("battered_grade")
                || arch == "fort"
                || (!archetypeLockedByVision && BatteredTitleRegex.IsMatch(matchTitle)));
        bool hasCornerButtresses = hasBatteredGrade && !isPolygonal && !hasFortBastion
            && (arch is "church" or "fort" || (!archetypeLockedByVision && ButtressTitleRegex.IsMatch(matchTitle)));
        bool hasCruciformPlan = !isPolygonal && !isAnyBridge && !isLighthouse && !hasFortBastion && arch != "fort"
            && (((arch == "church" || isChurchTitle) && w >= 11.0 && !(roofLockedByVision && !string.Equals(row.RoofForm, "dome", StringComparison.OrdinalIgnoreCase)))
                || (tagSet.Contains("cruciform_plan") && arch is "civic_hall" or "courthouse"));

        // 2. Vertical signature features (Dome / Tower / Spire / Cupola / Onion Dome)
        bool hasTower = false;
        double towerRadius = 2.4;
        double towerHeight = 12.0;
        int towerSides = 12;
        string towerPos = "front_center";
        bool hasDome = false;
        bool hasOnionDome = false;
        double domeRadius = 3.2;
        double domeHeight = 3.4;
        string domeMat = MaterialClass.CopperPatina;
        bool hasCupola = false;
        bool hasSpire = false;
        double spireHeight = 6.0;

        if (isOpenTrussBridge)
        {
            // Open steel/timber truss bridge has no house towers/domes
        }
        else if (isLighthouse)
        {
            hasTower = true;
            towerPos = "center";
            towerSides = 16;
            towerRadius = Math.Round(Math.Clamp(Math.Min(w, d) * 0.26, 1.8, 3.2), 2);
            towerHeight = Math.Round(Math.Clamp(eave + 11.0, 14.0, 22.0), 2);
            hasDome = true;
            domeRadius = Math.Round(towerRadius * 0.65, 2);
            domeHeight = 1.8;
            domeMat = MaterialClass.CopperPatina;
        }
        else if (isObservatory)
        {
            hasDome = true;
            domeRadius = Math.Round(Math.Clamp(Math.Min(w, d) * 0.28, 2.8, 5.2), 2);
            domeHeight = Math.Round(Math.Clamp(domeRadius * 1.05, 3.0, 5.6), 2);
            domeMat = MaterialClass.Metal;
        }
        else if (!isPolygonal && (arch == "church" || isChurchTitle))
        {
            if (isOrthodox && !(roofLockedByVision && !string.Equals(row.RoofForm, "dome", StringComparison.OrdinalIgnoreCase)))
            {
                hasOnionDome = true;
                domeMat = MaterialClass.CopperPatina;
            }
            else if (string.Equals(row.RoofForm, "dome", StringComparison.OrdinalIgnoreCase)
                || (!roofLockedByVision && (isOrthodoxOrMission || tagSet.Contains("onion_or_ribbed_dome"))))
            {
                hasDome = true;
                domeRadius = Math.Round(Math.Clamp(Math.Min(w, d) * 0.22, 2.0, 4.4), 2);
                domeHeight = Math.Round(Math.Clamp(domeRadius * 1.15, 2.4, 5.0), 2);
                domeMat = string.Equals(roofMat, MaterialClass.Terracotta, StringComparison.OrdinalIgnoreCase)
                    ? MaterialClass.Terracotta
                    : MaterialClass.CopperPatina;
                hasCupola = true;
            }
            else if (roofLockedByVision && row.RoofForm is "gable" or "hip" or "flat")
            {
                // Clean historic gable/hip church or mission without phantom dome or oversized spire
                hasCupola = row.RoofForm != "flat" && w >= 11.5;
            }
            else
            {
                hasTower = true;
                towerPos = "front_center";
                towerSides = 4;
                towerRadius = Math.Round(Math.Clamp(Math.Min(w, d) * 0.14, 1.8, 2.8), 2);
                towerHeight = Math.Round(Math.Clamp(ridge + 2.2, 10.5, 17.5), 2);
                hasSpire = true;
                spireHeight = Math.Round(Math.Clamp(w * 0.42, 6.5, 11.5), 2);
            }
        }
        else if (!isPolygonal && isCourthouse)
        {
            hasDome = true;
            domeRadius = Math.Round(Math.Clamp(Math.Min(w, d) * 0.22, 2.4, 5.0), 2);
            domeHeight = Math.Round(Math.Clamp(domeRadius * 1.05, 2.6, 5.5), 2);
            domeMat = MaterialClass.CopperPatina;
            hasCupola = true;
        }
        else if (!isPolygonal && isVictorian)
        {
            hasTower = true;
            towerPos = "corner_se";
            towerSides = 8;
            towerRadius = Math.Round(Math.Clamp(Math.Min(w, d) * 0.14, 1.6, 2.4), 2);
            towerHeight = Math.Round(Math.Clamp(eave + 2.8, 8.5, 13.0), 2);
            hasSpire = true;
            spireHeight = 3.8;
        }
        else if (!isPolygonal && !isAnyBridge && !hasFortBastion)
        {
            if (string.Equals(row.RoofForm, "dome", StringComparison.OrdinalIgnoreCase) && arch is "civic_hall" or "grand_estate" && w >= 18.0)
            {
                hasDome = true;
                domeRadius = Math.Round(Math.Clamp(Math.Min(w, d) * 0.18, 2.0, 3.8), 2);
                domeHeight = Math.Round(Math.Clamp(domeRadius * 0.95, 2.0, 4.0), 2);
                domeMat = MaterialClass.CopperPatina;
                hasCupola = true;
            }
            else if (arch is "civic_hall" or "railroad_depot" or "barn" or "industrial_mill" && w >= 14.0)
            {
                hasCupola = true;
            }
        }

        // 3. Front-face mutual exclusion: Cantilever Canopy OR Ornate Arcade OR Wrap Porch OR Classical Portico OR Simple Porch
        bool hasFrontCenterTower = hasTower && string.Equals(towerPos, "front_center", StringComparison.OrdinalIgnoreCase);
        bool hasCantileverCanopy = !isPolygonal && !isAnyBridge && !isLighthouse && !hasFrontCenterTower && !hasFortBastion
            && (arch == "railroad_depot" || (tagSet.Contains("cantilever_deck") && w >= 10.0));
        bool hasOrnateArcade = !hasCantileverCanopy && !isPolygonal && !isAnyBridge && !isLighthouse && !hasFrontCenterTower && !hasFortBastion
            && w >= 10.5
            && (tagSet.Contains("ornate_arcade") || tagSet.Contains("arch_extrusion"))
            && (arch is "civic_hall" or "courthouse" or "grand_estate" or "mansard_mansion"
                || ArcadeTitleRegex.IsMatch(matchTitle));
        int arcadeBays = Math.Clamp((int)Math.Round(w / 3.8), 3, 7);
        bool isDoubleTierArcade = hasOrnateArcade && eave >= 6.4
            && (arch is "grand_estate" or "civic_hall" || DoubleTierTitleRegex.IsMatch(matchTitle));

        bool hasWrapPorch = !hasCantileverCanopy && !hasOrnateArcade && !isPolygonal && !isAnyBridge && !isLighthouse && !hasFortBastion && !hasFrontCenterTower
            && (isVictorian || (arch == "grand_estate" && !GrandPorticoTitleRegex.IsMatch(matchTitle) && w >= 12.0));
        bool hasPortico = !hasCantileverCanopy && !hasOrnateArcade && !hasWrapPorch && !isPolygonal && !isAnyBridge && !isLighthouse && !hasFortBastion && !hasFrontCenterTower
            && (isCourthouse || GrandPorticoTitleRegex.IsMatch(matchTitle) || (arch == "church" && w >= 12.0));
        bool hasPorch = !hasCantileverCanopy && !hasOrnateArcade && !hasWrapPorch && !hasPortico && !isPolygonal && !isAnyBridge && !isLighthouse && !hasFortBastion && !hasFrontCenterTower
            && (arch is "cabin" or "standard" or "rowhouse");
        int bayWindowCount = !hasCantileverCanopy && !hasOrnateArcade && !hasWrapPorch && !hasPortico && !isPolygonal && !isAnyBridge && !isLighthouse && !hasFortBastion
            && (isVictorian || isMansard) ? 2 : 0;

        // 4. Roof normalization
        string rawRoof = (row.RoofForm ?? "gable").Trim().ToLowerInvariant();
        string compilerRoofForm;
        string displayRoofForm;
        if (isMansard)
        {
            compilerRoofForm = "hip";
            displayRoofForm = "mansard";
        }
        else if (rawRoof == "flat")
        {
            compilerRoofForm = "hip";
            displayRoofForm = "flat";
            ridge = Math.Min(ridge, eave + 1.45);
        }
        else if (rawRoof == "dome")
        {
            compilerRoofForm = "hip";
            displayRoofForm = hasDome ? "dome" : "hip";
        }
        else if (rawRoof is "hip" or "gambrel" or "gable")
        {
            compilerRoofForm = rawRoof;
            displayRoofForm = rawRoof;
        }
        else
        {
            compilerRoofForm = "gable";
            displayRoofForm = "gable";
        }

        // 5. KnownGeometryLimits — list ONLY still-unimplemented tags
        var knownLimits = new List<string>();
        foreach (var tag in rawTags)
        {
            if (isPolygonal && string.Equals(tag, "polygon_wall_loop", StringComparison.OrdinalIgnoreCase)) continue;
            if (isOpenTrussBridge && string.Equals(tag, "truss_web", StringComparison.OrdinalIgnoreCase)) continue;
            if (hasCantileverCanopy && string.Equals(tag, "cantilever_deck", StringComparison.OrdinalIgnoreCase)) continue;
            if (hasOnionDome && string.Equals(tag, "onion_or_ribbed_dome", StringComparison.OrdinalIgnoreCase)) continue;
            if (UnimplementedPrimitiveNotes.TryGetValue(tag, out var note) && !knownLimits.Contains(note, StringComparer.Ordinal))
                knownLimits.Add(note);
        }

        // 6. Openings, dormers, chimney, provenance
        int frontBays = isAnyBridge ? 0 : Math.Clamp((int)Math.Round(w / 3.4), 2, 7);
        var openings = frontBays > 0
            ? ArchitecturalDetailExtractor.BuildRhythmicOpenings(w, d, frontBays)
            : [];

        int dormers = (isAnyBridge || isLighthouse || isPolygonal || displayRoofForm == "flat")
            ? 0
            : isMansard
                ? 3
                : (arch is "grand_estate" or "victorian_turret" && compilerRoofForm is "gable" or "gambrel" && w >= 12.0 ? 2 : 0);

        string? chimneySide = (isAnyBridge || isLighthouse || isPolygonal || hasFortBastion || arch == "church")
            ? null
            : "west";

        string surveyId = string.IsNullOrWhiteSpace(row.SurveyId) ? row.ItemId.ToUpperInvariant() : row.SurveyId.Trim();
        string stateRegion = NormalizeStateRegion(row.StateRegion);
        string sheetsSuffix = row.SheetCount switch
        {
            <= 0 => "",
            1 => " (1 sheet)",
            _ => $" ({row.SheetCount} sheets)",
        };
        string subtitle = $"{surveyId} · {stateRegion}{sheetsSuffix}";
        string archive = row.Collection.Equals("HAER", StringComparison.OrdinalIgnoreCase) || surveyId.StartsWith("HAER", StringComparison.OrdinalIgnoreCase)
            ? "LoC HAER"
            : row.Collection.Equals("HALS", StringComparison.OrdinalIgnoreCase) || surveyId.StartsWith("HALS", StringComparison.OrdinalIgnoreCase)
                ? "LoC HALS"
                : "LoC HABS";
        string sheetCitation = row.SheetCount > 0
            ? $"LoC {surveyId} · {row.SheetCount} Measured Drawing Sheet{(row.SheetCount == 1 ? "" : "s")}"
            : $"LoC {surveyId} · Archival Measured Record";

        string seatTag = string.IsNullOrWhiteSpace(row.Seat) ? "loc-discovery-db" : row.Seat.Trim();
        var provenance = new ProvenanceReceipt(
            Archive: archive,
            SurveyId: surveyId,
            BuildingId: row.ItemId,
            SourceUrl: string.IsNullOrWhiteSpace(row.SourceUrl) ? $"https://www.loc.gov/item/{row.ItemId}/" : row.SourceUrl.Trim(),
            License: "Public Domain (Library of Congress HABS/HAER/HALS)",
            SheetCitation: sheetCitation,
            ReconciliationMaxDeltaMm: 0.0,
            ReconciliationGateMm: 25.0,
            SolverStatus: "PARAMETRIC_ESTIMATE",
            CompilationMethod: "parametric-habs-discovery",
            EvidenceTags: [arch, row.Category, stateRegion, $"gpu:{seatTag}"],
            CompiledAtUtc: compiledUtc);

        var extSpec = new ExtravagantFeatureSpec(
            Archetype: arch,
            HasTower: hasTower,
            TowerRadiusM: towerRadius,
            TowerHeightM: towerHeight,
            TowerSides: towerSides,
            TowerPosition: towerPos,
            HasDome: hasDome,
            DomeRadiusM: domeRadius,
            DomeHeightM: domeHeight,
            DomeMaterial: domeMat,
            HasCupola: hasCupola,
            HasSpire: hasSpire,
            SpireHeightM: spireHeight,
            HasWrapPorch: hasWrapPorch,
            IsMansardRoof: isMansard,
            BayWindowCount: bayWindowCount,
            SecondWing: null,
            HasWarmInteriorLighting: !isAnyBridge,
            BuildingCategory: row.Category,
            StateRegion: stateRegion,
            YearBuilt: row.YearBuilt.Trim(),
            ComplexityTier: string.IsNullOrWhiteSpace(row.Complexity) ? "Standard" : row.Complexity.Trim(),
            KnownGeometryLimits: knownLimits,
            HasOrnateArcade: hasOrnateArcade,
            ArcadeBays: arcadeBays,
            IsDoubleTierArcade: isDoubleTierArcade,
            HasBatteredGrade: hasBatteredGrade,
            HasCornerButtresses: hasCornerButtresses,
            HasCruciformPlan: hasCruciformPlan,
            HasFortBastion: hasFortBastion,
            HasOpenTrussBridge: isOpenTrussBridge,
            HasCantileverCanopy: hasCantileverCanopy,
            HasOnionDome: hasOnionDome);

        var footprint = new MassingFootprintInput(
            BuildingId: row.ItemId,
            Title: row.ShortTitle,
            Subtitle: subtitle,
            WidthM: Math.Round(w, 2),
            DepthM: Math.Round(d, 2),
            EaveHeightM: Math.Round(eave, 2),
            RidgeHeightM: Math.Round(ridge, 2),
            RidgeAxis: w >= d ? "x" : "z",
            RoofForm: compilerRoofForm,
            LowerWallMaterial: lowerMat,
            UpperWallMaterial: upperMat,
            RoofMaterial: roofMat,
            HasFoundationPlinth: !isAnyBridge,
            HasPorch: hasPorch,
            HasPortico: hasPortico,
            ChimneySide: chimneySide,
            DormerCount: dormers,
            IncludeInterior: !isAnyBridge && !isLighthouse,
            Openings: openings,
            SecondaryWing: null,
            Provenance: provenance,
            Extravagant: extSpec);

        return (footprint, displayRoofForm, knownLimits);
    }

    private static List<WorldKitCandidateRow> SelectWorldKitCandidates(
        string discoveryDbPath,
        int worldKitMax,
        HashSet<string> existingIds,
        HashSet<string> existingTitleKeys)
    {
        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = discoveryDbPath,
            Mode = SqliteOpenMode.ReadOnly,
        };
        using var conn = new SqliteConnection(csb.ToString());
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                item_id,
                survey_id,
                collection,
                title,
                state_region,
                year_built,
                source_url,
                description,
                has_measured_drawings,
                sheet_count,
                photo_count,
                rule_material,
                priority_rank
            FROM loc_items
            WHERE has_measured_drawings = 1 OR photo_count >= 1
            ORDER BY has_measured_drawings DESC, sheet_count DESC, photo_count DESC, priority_rank ASC
            """;

        var rawItems = new List<(string ItemId, string SurveyId, string Collection, string Title, string ShortTitle, string MatchTitle, string StateRegion, string YearBuilt, string SourceUrl, string Description, bool HasMeasured, int SheetCount, int PhotoCount, string RuleMaterial, int PriorityRank)>();
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                string itemId = reader.IsDBNull(0) ? "" : reader.GetString(0).Trim();
                string fullTitle = reader.IsDBNull(3) ? "" : reader.GetString(3).Trim();
                if (string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(fullTitle))
                    continue;
                string shortTitle = ExtractCleanShortTitle(fullTitle);
                if (string.IsNullOrWhiteSpace(shortTitle))
                    continue;
                string matchTitle = BuildMatchTitle(fullTitle, shortTitle);
                rawItems.Add((
                    ItemId: itemId,
                    SurveyId: reader.IsDBNull(1) ? "" : reader.GetString(1).Trim(),
                    Collection: reader.IsDBNull(2) ? "HABS" : reader.GetString(2).Trim(),
                    Title: fullTitle,
                    ShortTitle: shortTitle,
                    MatchTitle: matchTitle,
                    StateRegion: NormalizeStateRegion(reader.IsDBNull(4) ? "USA" : reader.GetString(4)),
                    YearBuilt: reader.IsDBNull(5) ? "" : reader.GetString(5).Trim(),
                    SourceUrl: reader.IsDBNull(6) ? "" : reader.GetString(6).Trim(),
                    Description: reader.IsDBNull(7) ? "" : reader.GetString(7).Trim(),
                    HasMeasured: !reader.IsDBNull(8) && reader.GetInt32(8) == 1,
                    SheetCount: reader.IsDBNull(9) ? 0 : reader.GetInt32(9),
                    PhotoCount: reader.IsDBNull(10) ? 0 : reader.GetInt32(10),
                    RuleMaterial: reader.IsDBNull(11) ? "" : reader.GetString(11).Trim(),
                    PriorityRank: reader.IsDBNull(12) ? int.MaxValue : reader.GetInt32(12)));
            }
        }

        var localSeenIds = new HashSet<string>(existingIds, StringComparer.OrdinalIgnoreCase);
        var localSeenTitles = new HashSet<string>(existingTitleKeys, StringComparer.OrdinalIgnoreCase);
        var selected = new List<WorldKitCandidateRow>(worldKitMax);

        int kitCount = WorldKitRules.Length;
        int baseQuota = worldKitMax / kitCount;
        int remainder = worldKitMax % kitCount;

        for (int k = 0; k < kitCount; k++)
        {
            if (selected.Count >= worldKitMax) break;
            int quota = baseQuota + (k < remainder ? 1 : 0);
            if (quota <= 0) continue;

            var rule = WorldKitRules[k];
            var measuredPool = new List<(int GenericPen, int BoostPen, int LongPen, int Index, string DisplayTitle, string TitleKey)>();
            var photoPool = new List<(int GenericPen, int BoostPen, int LongPen, int Index, string DisplayTitle, string TitleKey)>();

            for (int idx = 0; idx < rawItems.Count; idx++)
            {
                var item = rawItems[idx];
                if (localSeenIds.Contains(item.ItemId)) continue;
                if (!rule.IncludeRegex.IsMatch(item.MatchTitle)) continue;
                if (rule.ExcludeRegex.IsMatch(item.MatchTitle)) continue;

                string displayTitle = rule.IncludeRegex.IsMatch(item.ShortTitle) ? item.ShortTitle : item.MatchTitle;
                string titleKey = NormalizeTitleKey(displayTitle);
                if (string.IsNullOrWhiteSpace(titleKey) || localSeenTitles.Contains(titleKey)) continue;

                int genericPen = GenericWorldKitTitles.Contains(displayTitle) ? 1 : 0;
                int boostPen = (rule.BoostRegex is not null && rule.BoostRegex.IsMatch(item.MatchTitle)) ? 0 : 1;
                int longPen = displayTitle.Length > 68 ? 1 : 0;
                var cand = (genericPen, boostPen, longPen, idx, displayTitle, titleKey);

                if (item.HasMeasured)
                    measuredPool.Add(cand);
                else
                    photoPool.Add(cand);
            }

            measuredPool.Sort((a, b) =>
            {
                int c = a.GenericPen.CompareTo(b.GenericPen);
                if (c != 0) return c;
                c = a.BoostPen.CompareTo(b.BoostPen);
                if (c != 0) return c;
                c = a.LongPen.CompareTo(b.LongPen);
                if (c != 0) return c;
                var ra = rawItems[a.Index];
                var rb = rawItems[b.Index];
                c = rb.SheetCount.CompareTo(ra.SheetCount);
                if (c != 0) return c;
                c = rb.PhotoCount.CompareTo(ra.PhotoCount);
                if (c != 0) return c;
                return ra.PriorityRank.CompareTo(rb.PriorityRank);
            });

            photoPool.Sort((a, b) =>
            {
                int c = a.GenericPen.CompareTo(b.GenericPen);
                if (c != 0) return c;
                c = a.BoostPen.CompareTo(b.BoostPen);
                if (c != 0) return c;
                c = a.LongPen.CompareTo(b.LongPen);
                if (c != 0) return c;
                var ra = rawItems[a.Index];
                var rb = rawItems[b.Index];
                c = rb.PhotoCount.CompareTo(ra.PhotoCount);
                if (c != 0) return c;
                return ra.PriorityRank.CompareTo(rb.PriorityRank);
            });

            var chosenStates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int pickedForKit = 0;

            void PickFrom(List<(int GenericPen, int BoostPen, int LongPen, int Index, string DisplayTitle, string TitleKey)> pool, int limit, bool allowRepeatState)
            {
                foreach (var cand in pool)
                {
                    if (pickedForKit >= limit || selected.Count >= worldKitMax) break;
                    var item = rawItems[cand.Index];
                    if (localSeenIds.Contains(item.ItemId) || localSeenTitles.Contains(cand.TitleKey)) continue;
                    if (!allowRepeatState && chosenStates.Contains(item.StateRegion)) continue;

                    chosenStates.Add(item.StateRegion);
                    localSeenIds.Add(item.ItemId);
                    localSeenTitles.Add(cand.TitleKey);
                    selected.Add(new WorldKitCandidateRow(
                        WorldKitKind: rule.Kind,
                        ItemId: item.ItemId,
                        SurveyId: item.SurveyId,
                        Collection: item.Collection,
                        Title: item.Title,
                        DisplayTitle: cand.DisplayTitle,
                        StateRegion: item.StateRegion,
                        YearBuilt: item.YearBuilt,
                        SourceUrl: item.SourceUrl,
                        Description: item.Description,
                        HasMeasuredDrawings: item.HasMeasured,
                        SheetCount: item.SheetCount,
                        PhotoCount: item.PhotoCount,
                        RuleMaterial: item.RuleMaterial,
                        PriorityRank: item.PriorityRank));
                    pickedForKit++;
                }
            }

            // Measured drawings first (state-diversified, then same-state backfill up to quota)
            PickFrom(measuredPool, quota, allowRepeatState: false);
            if (pickedForKit < quota)
                PickFrom(measuredPool, quota, allowRepeatState: true);

            // Photo-documented fallback ONLY for rare buckets where measured count < 3
            int fallbackTarget = Math.Min(3, quota);
            if (pickedForKit < fallbackTarget)
                PickFrom(photoPool, fallbackTarget, allowRepeatState: false);
            if (pickedForKit < fallbackTarget)
                PickFrom(photoPool, fallbackTarget, allowRepeatState: true);
        }

        return selected;
    }

    private static (MassingFootprintInput Footprint, string DisplayRoofForm, IReadOnlyList<string> KnownLimits) BuildWorldKitFootprint(
        WorldKitCandidateRow row,
        string compiledUtc)
    {
        double uW = HashUnit(row.ItemId, 0);
        double uD = HashUnit(row.ItemId, 1);
        double uE = HashUnit(row.ItemId, 2);
        double uR = HashUnit(row.ItemId, 3);

        static double Lerp(double lo, double hi, double u) => Math.Round(lo + (hi - lo) * u, 2);

        string kit = row.WorldKitKind;
        bool isWatermill = kit == "watermill_wheel";
        string ruleMat = SanitizeWallMaterial(row.RuleMaterial, "");

        double w, d, eave, ridge;
        string lowerMat, upperMat, roofMat, compilerRoofForm, displayRoofForm;

        switch (kit)
        {
            case "stone_arch_viaduct":
                w = Lerp(24.0, 36.0, uW);
                d = Lerp(6.5, 9.5, uD);
                eave = Lerp(6.5, 10.0, uE);
                ridge = Math.Round(eave + 1.0, 2);
                lowerMat = ruleMat is MaterialClass.Brick or MaterialClass.Limestone or MaterialClass.Concrete ? ruleMat : MaterialClass.Stone;
                upperMat = MaterialClass.Limestone;
                roofMat = MaterialClass.Slate;
                compilerRoofForm = "hip";
                displayRoofForm = "arch";
                break;

            case "suspension_bridge":
                w = Lerp(30.0, 38.0, uW);
                d = Lerp(7.0, 9.5, uD);
                eave = Lerp(5.5, 7.5, uE);
                ridge = Lerp(14.0, 18.0, uR);
                lowerMat = ruleMat is MaterialClass.Concrete or MaterialClass.Limestone ? ruleMat : MaterialClass.Stone;
                upperMat = MaterialClass.WroughtIron;
                roofMat = MaterialClass.Metal;
                compilerRoofForm = "hip";
                displayRoofForm = "suspension";
                break;

            case "dam_and_lock":
                w = Lerp(22.0, 32.0, uW);
                d = Lerp(10.0, 14.0, uD);
                eave = Lerp(6.5, 9.5, uE);
                ridge = Math.Round(eave + 1.5, 2);
                lowerMat = ruleMat is MaterialClass.Concrete or MaterialClass.Limestone ? ruleMat : MaterialClass.Stone;
                upperMat = MaterialClass.Concrete;
                roofMat = MaterialClass.Slate;
                compilerRoofForm = "hip";
                displayRoofForm = "spillway";
                break;

            case "water_tower":
                w = Lerp(7.5, 10.0, uW);
                d = w;
                eave = Lerp(11.0, 15.0, uE);
                ridge = Math.Round(eave + 3.5, 2);
                lowerMat = ruleMat is MaterialClass.Stone or MaterialClass.Brick or MaterialClass.Limestone ? ruleMat : MaterialClass.Timber;
                upperMat = MaterialClass.Timber;
                roofMat = MaterialClass.Shingle;
                compilerRoofForm = "hip";
                displayRoofForm = "conical";
                break;

            case "fire_lookout":
                w = Lerp(7.0, 8.5, uW);
                d = w;
                eave = Lerp(14.0, 18.0, uE);
                ridge = Math.Round(eave + 3.0, 2);
                lowerMat = MaterialClass.Timber;
                upperMat = MaterialClass.PaintedClapboard;
                roofMat = MaterialClass.Metal;
                compilerRoofForm = "hip";
                displayRoofForm = "hip";
                break;

            case "windmill":
                w = Lerp(8.5, 11.0, uW);
                d = w;
                eave = Lerp(9.5, 12.5, uE);
                ridge = Math.Round(eave + 3.5, 2);
                lowerMat = ruleMat is MaterialClass.Stone or MaterialClass.Brick or MaterialClass.Limestone ? ruleMat : MaterialClass.Stone;
                upperMat = MaterialClass.Timber;
                roofMat = MaterialClass.Shingle;
                compilerRoofForm = "hip";
                displayRoofForm = "conical";
                break;

            case "watermill_wheel":
                w = Lerp(13.0, 18.0, uW);
                d = Lerp(9.0, 13.0, uD);
                eave = Lerp(5.0, 7.2, uE);
                ridge = Math.Round(eave + 2.8, 2);
                lowerMat = ruleMat is MaterialClass.Stone or MaterialClass.Brick ? ruleMat : MaterialClass.Stone;
                upperMat = MaterialClass.Timber;
                roofMat = uR >= 0.5 ? MaterialClass.Metal : MaterialClass.Shingle;
                compilerRoofForm = "gable";
                displayRoofForm = "gable";
                break;

            case "blast_furnace":
                w = Lerp(12.0, 16.0, uW);
                d = Lerp(11.0, 15.0, uD);
                eave = Lerp(9.5, 12.5, uE);
                ridge = Math.Round(eave + 5.0, 2);
                lowerMat = ruleMat is MaterialClass.Stone or MaterialClass.Concrete ? ruleMat : MaterialClass.Brick;
                upperMat = MaterialClass.WroughtIron;
                roofMat = MaterialClass.Metal;
                compilerRoofForm = "hip";
                displayRoofForm = "industrial";
                break;

            case "obelisk":
                w = Lerp(8.0, 10.0, uW);
                d = w;
                eave = Lerp(20.0, 28.0, uE);
                ridge = Math.Round(eave + 4.0, 2);
                lowerMat = ruleMat is MaterialClass.Stone or MaterialClass.Brick ? ruleMat : MaterialClass.Limestone;
                upperMat = MaterialClass.Limestone;
                roofMat = MaterialClass.Limestone;
                compilerRoofForm = "hip";
                displayRoofForm = "pyramid";
                break;

            case "triumphal_arch":
                w = Lerp(12.0, 16.0, uW);
                d = Lerp(4.2, 6.0, uD);
                eave = Lerp(8.5, 11.5, uE);
                ridge = Math.Round(eave + 2.2, 2);
                lowerMat = ruleMat is MaterialClass.Stone or MaterialClass.Brick ? ruleMat : MaterialClass.Limestone;
                upperMat = MaterialClass.Limestone;
                roofMat = MaterialClass.Slate;
                compilerRoofForm = "hip";
                displayRoofForm = "arch";
                break;

            case "gazebo_pavilion":
                w = Lerp(7.5, 10.0, uW);
                d = w;
                eave = Lerp(4.0, 4.8, uE);
                ridge = Math.Round(eave + 3.0, 2);
                lowerMat = ruleMat is MaterialClass.Stone or MaterialClass.Limestone ? ruleMat : MaterialClass.PaintedClapboard;
                upperMat = MaterialClass.Timber;
                roofMat = MaterialClass.CopperPatina;
                compilerRoofForm = "hip";
                displayRoofForm = "pavilion";
                break;

            case "pueblo_terraces":
                w = Lerp(18.0, 26.0, uW);
                d = Lerp(14.0, 18.0, uD);
                eave = Lerp(8.2, 9.5, uE);
                ridge = Math.Round(eave + 1.0, 2);
                lowerMat = MaterialClass.HearthMasonry;
                upperMat = MaterialClass.Limestone;
                roofMat = MaterialClass.Timber;
                compilerRoofForm = "hip";
                displayRoofForm = "terraced";
                break;

            case "historic_ship":
                w = Lerp(26.0, 36.0, uW);
                d = Lerp(6.5, 9.0, uD);
                eave = Lerp(4.2, 5.5, uE);
                ridge = Lerp(18.0, 22.0, uR);
                lowerMat = MaterialClass.Log;
                upperMat = MaterialClass.Timber;
                roofMat = MaterialClass.PaintedClapboard;
                compilerRoofForm = "hip";
                displayRoofForm = "rigged";
                break;

            case "timber_trestle":
                w = Lerp(28.0, 38.0, uW);
                d = Lerp(4.8, 6.0, uD);
                eave = Lerp(8.5, 13.0, uE);
                ridge = Math.Round(eave + 1.2, 2);
                lowerMat = MaterialClass.Log;
                upperMat = MaterialClass.Timber;
                roofMat = MaterialClass.WroughtIron;
                compilerRoofForm = "hip";
                displayRoofForm = "trestle";
                break;

            case "railroad_roundhouse":
                w = Lerp(28.0, 34.0, uW);
                d = Lerp(22.0, 27.0, uD);
                eave = Lerp(5.5, 6.8, uE);
                ridge = Math.Round(eave + 2.8, 2);
                lowerMat = ruleMat is MaterialClass.Stone or MaterialClass.Concrete ? ruleMat : MaterialClass.Brick;
                upperMat = MaterialClass.Slate;
                roofMat = MaterialClass.Slate;
                compilerRoofForm = "hip";
                displayRoofForm = "roundhouse";
                break;

            case "drawbridge":
                w = Lerp(30.0, 38.0, uW);
                d = Lerp(6.8, 8.6, uD);
                eave = Lerp(4.6, 6.2, uE);
                ridge = Math.Round(eave + 11.5, 2);
                lowerMat = MaterialClass.Concrete;
                upperMat = MaterialClass.WroughtIron;
                roofMat = MaterialClass.CopperPatina;
                compilerRoofForm = "hip";
                displayRoofForm = "bascule";
                break;

            case "star_fort":
                w = Lerp(28.0, 36.0, uW);
                d = w;
                eave = Lerp(5.8, 7.6, uE);
                ridge = Math.Round(eave + 3.2, 2);
                lowerMat = ruleMat is MaterialClass.Brick or MaterialClass.Limestone ? ruleMat : MaterialClass.Stone;
                upperMat = MaterialClass.Limestone;
                roofMat = MaterialClass.Terracotta;
                compilerRoofForm = "hip";
                displayRoofForm = "bastion";
                break;

            case "mine_headframe":
                w = Lerp(22.0, 28.0, uW);
                d = Lerp(11.0, 14.0, uD);
                eave = Lerp(15.0, 19.0, uE);
                ridge = Math.Round(eave + 4.2, 2);
                lowerMat = MaterialClass.WroughtIron;
                upperMat = MaterialClass.Metal;
                roofMat = MaterialClass.Slate;
                compilerRoofForm = "hip";
                displayRoofForm = "headframe";
                break;

            case "radar_observatory":
                w = Lerp(24.0, 30.0, uW);
                d = Lerp(15.0, 19.0, uD);
                eave = Lerp(9.5, 12.5, uE);
                ridge = Math.Round(eave + 9.5, 2);
                lowerMat = MaterialClass.Concrete;
                upperMat = MaterialClass.PaintedClapboard;
                roofMat = MaterialClass.Metal;
                compilerRoofForm = "dome";
                displayRoofForm = "radome";
                break;

            case "timber_pier":
            default:
                w = Lerp(22.0, 32.0, uW);
                d = Lerp(8.0, 11.0, uD);
                eave = Lerp(3.2, 4.2, uE);
                ridge = Math.Round(eave + 1.8, 2);
                lowerMat = MaterialClass.Log;
                upperMat = MaterialClass.Timber;
                roofMat = MaterialClass.Shingle;
                compilerRoofForm = "hip";
                displayRoofForm = "pier";
                break;
        }

        string surveyId = string.IsNullOrWhiteSpace(row.SurveyId) ? row.ItemId.ToUpperInvariant() : row.SurveyId.Trim();
        string stateRegion = NormalizeStateRegion(row.StateRegion);
        string recordSuffix = row.HasMeasuredDrawings && row.SheetCount > 0
            ? $" ({row.SheetCount} sheet{(row.SheetCount == 1 ? "" : "s")})"
            : row.PhotoCount > 0
                ? $" ({row.PhotoCount} photos)"
                : "";
        string subtitle = $"{surveyId} · {stateRegion}{recordSuffix}";
        string archive = row.Collection.Equals("HAER", StringComparison.OrdinalIgnoreCase) || surveyId.StartsWith("HAER", StringComparison.OrdinalIgnoreCase)
            ? "LoC HAER"
            : row.Collection.Equals("HALS", StringComparison.OrdinalIgnoreCase) || surveyId.StartsWith("HALS", StringComparison.OrdinalIgnoreCase)
                ? "LoC HALS"
                : "LoC HABS";
        string sheetCitation = row.HasMeasuredDrawings && row.SheetCount > 0
            ? $"LoC {surveyId} · {row.SheetCount} Measured Drawing Sheet{(row.SheetCount == 1 ? "" : "s")}"
            : $"LoC {surveyId} · Archival Photo-Documented Engineering Record ({row.PhotoCount} photos)";

        var knownLimits = new List<string>
        {
            $"World-Builder Kit parametric massing ({kit}) synthesized from archival {archive} record; fine rigging, mechanical linkages, and terrain contours simplified to watertight CAD solids",
        };

        var openings = isWatermill
            ? ArchitecturalDetailExtractor.BuildRhythmicOpenings(w, d, Math.Clamp((int)Math.Round(w / 3.4), 3, 5))
            : [];

        var provenance = new ProvenanceReceipt(
            Archive: archive,
            SurveyId: surveyId,
            BuildingId: row.ItemId,
            SourceUrl: string.IsNullOrWhiteSpace(row.SourceUrl) ? $"https://www.loc.gov/item/{row.ItemId}/" : row.SourceUrl.Trim(),
            License: "Public Domain (Library of Congress HABS/HAER/HALS)",
            SheetCitation: sheetCitation,
            ReconciliationMaxDeltaMm: 0.0,
            ReconciliationGateMm: 25.0,
            SolverStatus: "PARAMETRIC_ESTIMATE",
            CompilationMethod: "parametric-world-kit",
            EvidenceTags: [kit, "World Props", stateRegion, row.HasMeasuredDrawings ? $"sheets:{row.SheetCount}" : $"photos:{row.PhotoCount}"],
            CompiledAtUtc: compiledUtc);

        var extSpec = new ExtravagantFeatureSpec(
            Archetype: kit,
            HasWarmInteriorLighting: isWatermill,
            BuildingCategory: "World Props",
            StateRegion: stateRegion,
            YearBuilt: row.YearBuilt.Trim(),
            ComplexityTier: "World Kit",
            KnownGeometryLimits: knownLimits,
            WorldKitKind: kit);

        var footprint = new MassingFootprintInput(
            BuildingId: row.ItemId,
            Title: row.DisplayTitle,
            Subtitle: subtitle,
            WidthM: w,
            DepthM: d,
            EaveHeightM: eave,
            RidgeHeightM: ridge,
            RidgeAxis: w >= d ? "x" : "z",
            RoofForm: compilerRoofForm,
            LowerWallMaterial: lowerMat,
            UpperWallMaterial: upperMat,
            RoofMaterial: roofMat,
            HasFoundationPlinth: isWatermill,
            HasPorch: false,
            HasPortico: false,
            ChimneySide: isWatermill ? "west" : null,
            DormerCount: 0,
            IncludeInterior: isWatermill,
            Openings: openings,
            SecondaryWing: null,
            Provenance: provenance,
            Extravagant: extSpec);

        return (footprint, displayRoofForm, knownLimits);
    }

    private static double HashUnit(string seed, int channel)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{seed}:{channel}"));
        uint val = BitConverter.ToUInt32(bytes, 0);
        return val / (double)uint.MaxValue;
    }

    private static string NormalizeStateRegion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "USA";
        string s = raw.Trim();
        if (s.Equals("Virgin Islands", StringComparison.OrdinalIgnoreCase)
            || s.Equals("US Virgin Islands", StringComparison.OrdinalIgnoreCase)
            || s.Equals("Virgin Islands (U.S.)", StringComparison.OrdinalIgnoreCase))
        {
            return "U.S. Virgin Islands";
        }
        return s;
    }

    private static string ExtractCleanShortTitle(string fullTitle)
    {
        if (string.IsNullOrWhiteSpace(fullTitle)) return "";
        int depth = 0;
        int cut = fullTitle.Length;
        for (int i = 0; i < fullTitle.Length; i++)
        {
            char ch = fullTitle[i];
            if (ch == '(') depth++;
            else if (ch == ')' && depth > 0) depth--;
            else if (ch == ',' && depth == 0)
            {
                cut = i;
                break;
            }
        }
        return fullTitle[..cut].Trim();
    }

    private static string BuildMatchTitle(string fullTitle, string shortTitle)
    {
        if (string.IsNullOrWhiteSpace(fullTitle)) return shortTitle;
        // Include optional 2nd comma segment only if it names a sub-building rather than a street address or county
        int depth = 0;
        int firstComma = -1;
        int secondComma = fullTitle.Length;
        for (int i = 0; i < fullTitle.Length; i++)
        {
            char ch = fullTitle[i];
            if (ch == '(') depth++;
            else if (ch == ')' && depth > 0) depth--;
            else if (ch == ',' && depth == 0)
            {
                if (firstComma < 0) firstComma = i;
                else { secondComma = i; break; }
            }
        }
        if (firstComma < 0 || firstComma + 1 >= fullTitle.Length)
            return shortTitle;
        string second = fullTitle[(firstComma + 1)..secondComma].Trim();
        if (string.IsNullOrWhiteSpace(second) || second.Length > 60 || AddressSegmentRegex.IsMatch(second))
            return shortTitle;
        return $"{shortTitle}, {second}";
    }

    private static bool IsNonArchitecturalTitle(string shortTitle)
    {
        if (shortTitle.StartsWith("Town of ", StringComparison.OrdinalIgnoreCase)
            || shortTitle.StartsWith("City of ", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (NonArchitecturalTitleRegex.IsMatch(shortTitle))
            return true;
        if (DecorativeGateOrFenceRegex.IsMatch(shortTitle) && !ArchitecturalBuildingWordRegex.IsMatch(shortTitle))
            return true;
        return false;
    }

    private static string NormalizeTitleKey(string shortTitle)
    {
        string stripped = Regex.Replace(shortTitle ?? "", @"\s*\([^)]*\)\s*", " ");
        stripped = Regex.Replace(stripped, @"\s+complex\b", "", RegexOptions.IgnoreCase);
        return Regex.Replace(stripped, @"\s+", " ").Trim().ToLowerInvariant();
    }

    private static string SanitizeWallMaterial(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        string m = raw.Trim().ToLowerInvariant();
        if (m is MaterialClass.Glass or MaterialClass.WarmPlaster) return fallback;
        return MaterialPalette.All.ContainsKey(m) ? m : fallback;
    }

    private static string SanitizeRoofMaterial(string? raw)
    {
        string m = (raw ?? "").Trim().ToLowerInvariant();
        return m switch
        {
            MaterialClass.Shingle or MaterialClass.Slate or MaterialClass.Metal
                or MaterialClass.CopperPatina or MaterialClass.Terracotta or MaterialClass.Timber => m,
            MaterialClass.Brick => MaterialClass.Terracotta,
            MaterialClass.Stone or MaterialClass.Concrete or MaterialClass.Limestone => MaterialClass.Slate,
            MaterialClass.WroughtIron => MaterialClass.Metal,
            _ => MaterialClass.Shingle,
        };
    }

    private static string SanitizeVisualWallMaterial(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        string m = raw.Trim().ToLowerInvariant();
        if (m == MaterialClass.Glass) return fallback;
        return MaterialPalette.All.ContainsKey(m) ? m : fallback;
    }

    private static string SanitizeVisualRoofMaterial(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        string m = raw.Trim().ToLowerInvariant();
        return m switch
        {
            MaterialClass.Shingle or MaterialClass.Slate or MaterialClass.Metal
                or MaterialClass.CopperPatina or MaterialClass.Terracotta or MaterialClass.Timber
                or MaterialClass.WroughtIron => m,
            MaterialClass.Brick => MaterialClass.Terracotta,
            MaterialClass.Stone or MaterialClass.Concrete or MaterialClass.Limestone => MaterialClass.Slate,
            _ => fallback,
        };
    }

    private static Dictionary<string, VisualGroundingOverride> LoadVisualOverrides(string? dbPath, double minConfidence)
    {
        var map = new Dictionary<string, VisualGroundingOverride>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
            return map;

        try
        {
            var csb = new SqliteConnectionStringBuilder { DataSource = dbPath, Mode = SqliteOpenMode.ReadOnly };
            using var conn = new SqliteConnection(csb.ToString());
            conn.Open();

            using var check = conn.CreateCommand();
            check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'visual_grounding'";
            if (Convert.ToInt32(check.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
                return map;

            var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var info = conn.CreateCommand())
            {
                info.CommandText = "PRAGMA table_info(visual_grounding);";
                using var ir = info.ExecuteReader();
                while (ir.Read()) cols.Add(ir.GetString(1));
            }
            bool hasDaymark = cols.Contains("daymark_pattern");
            bool hasTints = cols.Contains("albedo_tints_json");
            bool hasArch = cols.Contains("resolved_archetype");
            bool hasRoofForm = cols.Contains("resolved_roof_form");

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                SELECT item_id, photo_source, audit_mode, vlm_seat,
                       resolved_lower_mat, resolved_upper_mat, resolved_roof_mat, resolved_dome_mat,
                       confidence,
                       {(hasDaymark ? "COALESCE(daymark_pattern, 'none')" : "'none'")},
                       {(hasTints ? "COALESCE(albedo_tints_json, '{}')" : "'{}'")},
                       {(hasArch ? "COALESCE(resolved_archetype, '')" : "''")},
                       {(hasRoofForm ? "COALESCE(resolved_roof_form, '')" : "''")}
                FROM visual_grounding
                WHERE confidence >= $minConf;
                """;
            cmd.Parameters.AddWithValue("$minConf", minConfidence);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string id = r.IsDBNull(0) ? "" : r.GetString(0).Trim();
                if (string.IsNullOrWhiteSpace(id)) continue;
                map[id] = new VisualGroundingOverride(
                    ItemId: id,
                    PhotoSource: r.IsDBNull(1) ? "wikimedia_commons" : r.GetString(1).Trim(),
                    AuditMode: r.IsDBNull(2) ? "visual_audit" : r.GetString(2).Trim(),
                    VlmSeat: r.IsDBNull(3) ? "" : r.GetString(3).Trim(),
                    LowerMat: r.IsDBNull(4) ? "" : r.GetString(4).Trim(),
                    UpperMat: r.IsDBNull(5) ? "" : r.GetString(5).Trim(),
                    RoofMat: r.IsDBNull(6) ? "" : r.GetString(6).Trim(),
                    DomeMat: r.IsDBNull(7) ? "" : r.GetString(7).Trim(),
                    Confidence: r.IsDBNull(8) ? 0.0 : r.GetDouble(8),
                    DaymarkPattern: r.IsDBNull(9) ? "none" : r.GetString(9).Trim().ToLowerInvariant(),
                    AlbedoTintsJson: r.IsDBNull(10) ? "{}" : r.GetString(10).Trim(),
                    ResolvedArchetype: r.IsDBNull(11) ? "" : r.GetString(11).Trim().ToLowerInvariant(),
                    ResolvedRoofForm: r.IsDBNull(12) ? "" : r.GetString(12).Trim().ToLowerInvariant());
            }
        }
        catch (SqliteException ex)
        {
            Console.WriteLine($"[Catalog] Skipping visual_grounding load ({ex.Message})");
        }
        return map;
    }

    private static readonly HashSet<string> ValidVisualArchetypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "church", "fort", "lighthouse", "courthouse", "civic_hall", "grand_estate",
        "mansard_mansion", "victorian_turret", "octagon_house", "round_barn",
        "railroad_depot", "barn", "industrial_mill", "cabin", "standard", "rowhouse",
    };

    private static readonly HashSet<string> ValidVisualRoofForms = new(StringComparer.OrdinalIgnoreCase)
    {
        "gable", "hip", "gambrel", "mansard", "flat", "dome",
    };

    private static (DiscoveryCandidateRow Row, bool ArchLocked, bool RoofLocked) ApplyVisualDiscoveryHints(
        DiscoveryCandidateRow row,
        IReadOnlyDictionary<string, VisualGroundingOverride> overrides)
    {
        if (!overrides.TryGetValue(row.ItemId, out var ov) || ov.Confidence < 0.85)
            return (row, false, false);

        string arch = row.Archetype;
        bool archLocked = false;
        if (!string.IsNullOrWhiteSpace(ov.ResolvedArchetype) && ValidVisualArchetypes.Contains(ov.ResolvedArchetype))
        {
            arch = ov.ResolvedArchetype;
            archLocked = true;
        }

        string roof = row.RoofForm;
        bool roofLocked = false;
        if (!string.IsNullOrWhiteSpace(ov.ResolvedRoofForm) && ValidVisualRoofForms.Contains(ov.ResolvedRoofForm))
        {
            roof = ov.ResolvedRoofForm;
            roofLocked = true;
        }

        return (row with { Archetype = arch, RoofForm = roof }, archLocked, roofLocked);
    }

    private static MassingFootprintInput ApplyVisualOverride(
        MassingFootprintInput footprint,
        IReadOnlyDictionary<string, VisualGroundingOverride> overrides)
    {
        if (!overrides.TryGetValue(footprint.BuildingId, out var ov))
            return footprint;

        string lower = SanitizeVisualWallMaterial(ov.LowerMat, footprint.LowerWallMaterial);
        string upper = SanitizeVisualWallMaterial(ov.UpperMat, lower);
        string roof = SanitizeVisualRoofMaterial(ov.RoofMat, footprint.RoofMaterial);

        var wing = footprint.SecondaryWing is not null
            ? footprint.SecondaryWing with { WallMaterial = lower }
            : null;

        var ext = footprint.Extravagant;
        if (ext is not null)
        {
            string domeMat = !string.IsNullOrWhiteSpace(ov.DomeMat)
                ? SanitizeVisualRoofMaterial(ov.DomeMat, ext.DomeMaterial)
                : (ext.HasDome || ext.HasOnionDome ? roof : ext.DomeMaterial);
            var secondWing = ext.SecondWing is not null
                ? ext.SecondWing with { WallMaterial = lower }
                : null;
            ext = ext with { DomeMaterial = domeMat, SecondWing = secondWing };
        }

        var extraTags = new List<string>
        {
            $"visual:{ov.PhotoSource}",
            $"visual_mode:{ov.AuditMode}",
            $"visual_conf:{ov.Confidence.ToString("F2", CultureInfo.InvariantCulture)}",
        };
        if (ov.DaymarkPattern is "horizontal_bands" or "spiral_bands")
            extraTags.Add($"visual_daymark:{ov.DaymarkPattern}");
        if (!string.IsNullOrWhiteSpace(ov.ResolvedArchetype) && ValidVisualArchetypes.Contains(ov.ResolvedArchetype))
            extraTags.Add($"visual_arch:{ov.ResolvedArchetype}");
        if (!string.IsNullOrWhiteSpace(ov.ResolvedRoofForm) && ValidVisualRoofForms.Contains(ov.ResolvedRoofForm))
            extraTags.Add($"visual_roof:{ov.ResolvedRoofForm}");
        if (!string.IsNullOrWhiteSpace(ov.AlbedoTintsJson) && ov.AlbedoTintsJson.StartsWith('{'))
        {
            try
            {
                using var td = JsonDocument.Parse(ov.AlbedoTintsJson);
                if (td.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in td.RootElement.EnumerateObject())
                    {
                        string hex = prop.Value.ValueKind == JsonValueKind.String ? (prop.Value.GetString() ?? "").Trim() : "";
                        if (hex.Length == 7 && hex[0] == '#')
                            extraTags.Add($"visual_tint:{prop.Name.Trim().ToLowerInvariant()}={hex.ToUpperInvariant()}");
                    }
                }
            }
            catch (JsonException) { }
        }

        var tags = footprint.Provenance.EvidenceTags
            .Concat(extraTags)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return footprint with
        {
            LowerWallMaterial = lower,
            UpperWallMaterial = upper,
            RoofMaterial = roof,
            SecondaryWing = wing,
            Extravagant = ext,
            Provenance = footprint.Provenance with { EvidenceTags = tags },
        };
    }

    private static List<string> ParseStringArray(string? json)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(json)) return list;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind == JsonValueKind.String)
                {
                    string s = (el.GetString() ?? "").Trim();
                    if (!string.IsNullOrEmpty(s))
                        list.Add(s);
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed tags JSON cleanly
        }
        return list;
    }

    private static object CompileAndExportOne(
        MassingFootprintInput footprint,
        string outputCatalogDir,
        string displayRoofForm,
        string category,
        string stateRegion,
        string yearBuilt,
        string complexityTier,
        string archetype,
        IReadOnlyList<string> knownGeometryLimits,
        string classifierSeat)
    {
        var ir = MassingCompiler.Compile(footprint);
        var meshes = SolidMeshBuilder.TriangulateAll(ir);
        var audit = SolidMeshBuilder.AuditWatertight(meshes);
        if (!audit.IsWatertight || audit.BoundaryEdgeCount != 0 || audit.NonManifoldEdgeCount != 0 || audit.DegenerateTriangleCount != 0)
            throw new InvalidOperationException($"Building '{footprint.BuildingId}' failed watertightness audit: {audit.Summary}");

        byte[] glb = GltfExporter.ExportGlb(ir);
        byte[] stl = StlExporter.ExportBinaryStl(ir, scaleDivisor: 100.0, zUpMillimeters: true);
        var obj = ObjExporter.Export(ir, "model.mtl");
        string bp = ValheimBlueprintAdapter.ExportBlueprint(ir);

        string bDir = Path.Combine(outputCatalogDir, footprint.BuildingId);
        Directory.CreateDirectory(bDir);

        string irJson = ir.ToJson();
        File.WriteAllText(Path.Combine(bDir, "model.archtwin.json"), irJson, Utf8NoBom);
        File.WriteAllBytes(Path.Combine(bDir, "model.glb"), glb);
        File.WriteAllBytes(Path.Combine(bDir, "model.stl"), stl);
        File.WriteAllText(Path.Combine(bDir, "model.obj"), obj.ObjText, Utf8NoBom);
        File.WriteAllText(Path.Combine(bDir, "model.mtl"), obj.MtlText, Utf8NoBom);
        File.WriteAllText(Path.Combine(bDir, "model.blueprint"), bp, Utf8NoBom);

        string glbSha = Sha256Hex(glb);
        string stlSha = Sha256Hex(stl);
        string matSummary = footprint.LowerWallMaterial == footprint.UpperWallMaterial
            ? footprint.LowerWallMaterial
            : $"{footprint.LowerWallMaterial} / {footprint.UpperWallMaterial}";
        string worldKit = (footprint.Extravagant?.WorldKitKind ?? "").Trim().ToLowerInvariant();
        string normState = NormalizeStateRegion(stateRegion);

        Console.WriteLine($"  [OK] {footprint.BuildingId,-10} {footprint.Provenance.SurveyId,-18} {archetype,-17} {audit.Summary} | glb={glb.Length / 1024.0:F1}KB");

        return new
        {
            id = footprint.BuildingId,
            surveyId = footprint.Provenance.SurveyId,
            title = footprint.Title,
            subtitle = footprint.Subtitle,
            category,
            stateRegion = normState,
            yearBuilt,
            complexityTier,
            archetype,
            worldKit,
            roofForm = displayRoofForm,
            primaryMaterial = matSummary,
            widthM = Math.Round(ir.Envelope.WidthM, 2),
            depthM = Math.Round(ir.Envelope.DepthM, 2),
            eaveHeightM = Math.Round(ir.Envelope.EaveHeightM, 2),
            ridgeHeightM = Math.Round(ir.Envelope.RidgeHeightM, 2),
            roofPitchDeg = Math.Round(ir.Envelope.RoofPitchDeg, 1),
            stories = ir.Envelope.Stories,
            reconciliationMaxDeltaMm = ir.Provenance.ReconciliationMaxDeltaMm,
            reconciliationGateMm = ir.Provenance.ReconciliationGateMm,
            compilationMethod = ir.Provenance.CompilationMethod,
            license = ir.Provenance.License,
            sheetCitation = ir.Provenance.SheetCitation,
            sourceUrl = ir.Provenance.SourceUrl,
            classifierSeat,
            knownGeometryLimits,
            irSha256 = ir.Provenance.IrSha256,
            glbSha256 = glbSha,
            stlSha256 = stlSha,
            solidCount = audit.SolidCount,
            triangleCount = audit.TriangleCount,
            watertight = audit.IsWatertight,
            artifacts = new
            {
                ir = $"catalog/{footprint.BuildingId}/model.archtwin.json",
                glb = $"catalog/{footprint.BuildingId}/model.glb",
                stl = $"catalog/{footprint.BuildingId}/model.stl",
                obj = $"catalog/{footprint.BuildingId}/model.obj",
                mtl = $"catalog/{footprint.BuildingId}/model.mtl",
                blueprint = $"catalog/{footprint.BuildingId}/model.blueprint",
            },
        };
    }

    private static List<CuratedBuildingSeed> BuildCuratedSeeds() =>
    [
        // 1. HABS CO-125-B — Altman Farm, Barn (1923, Denver CO)
        new CuratedBuildingSeed(
            "co0395", "HABS CO-125-B", "Altman Farm Gambrel Barn",
            "Gambrel Barn & Grain Elevator · Denver, CO (1923)",
            "LoC HABS CO-125-B · Measured Drawings 1–2 of 2 (Karen Hardaway, 1992)",
            "measured-fit", "https://www.loc.gov/item/co0395/", "Public Domain (Library of Congress HABS)",
            "Agricultural & Barns", "Colorado", "1923", "Measured-Fit", "gambrel_barn",
            ["Interior grain auger pit, lifting belt mechanism, and sloped metal feed chutes omitted from structural massing"],
            [
                new("w1", "plan_width", "north_elev", 24.384, 1.0, "Sheet 1: 80'-0\" (24.384m)"),
                new("w2", "plan_width", "section_aa", 24.366, 0.9, "Sheet 2: 79'-11.25\" check"),
                new("d1", "plan_depth", "section_aa", 8.839, 1.0, "Sheet 1: 28'-11\" (8.839m)"),
                new("d2", "plan_depth", "plan", 8.852, 0.9, "Sheet 2: axonometric span"),
                new("e1", "eave_height", "section_aa", 4.650, 1.0, "Sheet 1: upper clapboard eave plate"),
                new("r1", "ridge_height", "section_aa", 8.650, 1.0, "Sheet 1: gambrel plank-truss ridge"),
            ],
            RoofFormOverride: "gambrel",
            ChimneyOverride: "west"),

        // 2. HABS VA-1007 — 117 Cream Street House (1850, Charlottesville VA)
        new CuratedBuildingSeed(
            "va0044", "HABS VA-1007", "117 Cream Street House",
            "Jeffersonian Raised Cottage · Charlottesville, VA (1850)",
            "LoC HABS VA-1007 · Measured Drawings 1–5 of 5 (UVA School of Arch, 1975)",
            "measured-fit", "https://www.loc.gov/item/va0044/", "Public Domain (Library of Congress HABS)",
            "Historic Residences", "Virginia", "1850", "Measured-Fit", "jeffersonian_cottage",
            ["Classical cornice dentils, architrave profiles, and interior mantel pilasters simplified to planar solids"],
            [
                new("w1", "plan_width", "plan_1", 8.471, 1.0, "Sheet 2: 27'-9 1/2\""),
                new("w2", "plan_width", "plan_2", 8.458, 0.9, "Sheet 2: 2nd floor check"),
                new("d1", "plan_depth", "plan_1", 8.166, 1.0, "Sheet 2: 26'-9 1/2\""),
                new("e1", "eave_height", "section", 5.280, 1.0, "Sheet 5: raised masonry base + main story"),
                new("r1", "ridge_height", "section", 7.980, 1.0, "Sheet 5: 26'-2\" overall ridge"),
            ],
            HasPorticoOverride: true,
            DormerCountOverride: 2,
            ChimneyOverride: "east"),

        // 3. HABS TX-3522-B — Bastrop State Park Cabin No. 4 (1935, Bastrop TX)
        new CuratedBuildingSeed(
            "tx1037", "HABS TX-3522-B", "Bastrop Park Stone Cabin #4",
            "Load-Bearing Red Sandstone Cabin · Bastrop, TX (1935)",
            "LoC HABS TX-3522-B · Measured Drawings 1–5 of 5 (2003 Peterson Prize)",
            "measured-fit", "https://www.loc.gov/item/tx1037/", "Public Domain (Library of Congress HABS)",
            "Log & Stone Cabins", "Texas", "1935", "Measured-Fit", "stone_cabin",
            ["Battered sandstone wall taper and stepped sloping site grade approximated as vertical walls on flat plinth"],
            [
                new("w1", "plan_width", "plan", 14.884, 1.0, "Sheet 1: 48'-10\""),
                new("w2", "plan_width", "site_plan", 14.870, 0.8, "Sheet 1: site plan check"),
                new("d1", "plan_depth", "plan", 9.169, 1.0, "Sheet 1: 30'-1\""),
                new("e1", "eave_height", "north_elev", 2.950, 1.0, "Sheet 2-4: roof edge & 9'-10\" ceiling"),
                new("r1", "ridge_height", "north_elev", 4.650, 1.0, "Sheet 2-3: sandstone gable ridge"),
            ],
            HasPorchOverride: true,
            ChimneyOverride: "west"),

        // 4. HABS AK-221 — 105 Dunkel Street Cabin (1910, Fairbanks AK)
        new CuratedBuildingSeed(
            "ak0535", "HABS AK-221", "105 Dunkel Street Log Cabin",
            "White Spruce Log Cabin & Addition · Fairbanks, AK (1910)",
            "LoC HABS AK-221 · Measured Drawings 1–5 of 5 (Grant Crosby, NPS, 2007)",
            "measured-fit", "https://www.loc.gov/item/ak0535/", "Public Domain (Library of Congress HABS)",
            "Log & Stone Cabins", "Alaska", "1910", "Measured-Fit", "log_cabin",
            ["Individual saddle-notched white spruce log courses and protruding corner log crowns simplified to continuous wall slabs"],
            [
                new("w1", "plan_width", "plan", 6.299, 1.0, "Sheet 2: 20'-8\" main log cabin"),
                new("w2", "plan_width", "basement", 6.312, 0.8, "Sheet 2: 20'-8.5\" sill check"),
                new("d1", "plan_depth", "plan", 5.690, 1.0, "Sheet 2: 18'-8\""),
                new("e1", "eave_height", "elev", 2.850, 1.0, "Sheet 3: spruce log eave plate"),
                new("r1", "ridge_height", "elev", 4.750, 1.0, "Sheet 3: main cabin ridge"),
            ],
            WingOverride: new WingInput("east", 4.57, 4.20, 2.55, MaterialClass.Timber, "shed"),
            ChimneyOverride: "west"),

        // 5. HABS PA-1047 — Bertolet-Herbein Cabin (1740, Berks County PA)
        new CuratedBuildingSeed(
            "pa0119", "HABS PA-1047", "Bertolet-Herbein Log Cabin",
            "2-Story Pennsylvania-German Cabin · Berks County, PA (1740)",
            "LoC HABS PA-1047 · Measured Drawings 1–2 of 2 (Mission 66 / UPenn, 1958)",
            "measured-fit", "https://www.loc.gov/item/pa0119/", "Public Domain (Library of Congress HABS)",
            "Log & Stone Cabins", "Pennsylvania", "1740", "Measured-Fit", "colonial_log_cabin",
            ["Chamfered rough-hewn roof rafters without ridge pole and hand-forged shutter hardware omitted"],
            [
                new("w1", "plan_width", "plan_1", 9.093, 1.0, "Sheet 2: 29'-10\""),
                new("w2", "plan_width", "plan_2", 9.076, 0.9, "Sheet 2: 29'-9.3\" 2nd floor"),
                new("d1", "plan_depth", "plan_1", 6.528, 1.0, "Sheet 2: 21'-5\""),
                new("e1", "eave_height", "section", 4.700, 1.0, "Sheet 2: 2-story top of plate"),
                new("r1", "ridge_height", "section", 7.450, 1.0, "Sheet 2: steep colonial slate gable"),
            ],
            LowerMatOverride: MaterialClass.Log,
            UpperMatOverride: MaterialClass.Log,
            RoofMatOverride: MaterialClass.Slate,
            ChimneyOverride: "west"),

        // 6. HABS TN-52-A — The Hermitage, West Cabin (1800, Davidson County TN)
        new CuratedBuildingSeed(
            "tn0304", "HABS TN-52-A", "The Hermitage West Cabin",
            "Single-Pen Tulip Poplar Log House · Davidson County, TN (1800)",
            "LoC HABS TN-52-A · Measured Drawings 1–2 of 2 (Mark Schara / NPS, 1999)",
            "measured-fit", "https://www.loc.gov/item/tn0304/", "Public Domain (Library of Congress HABS)",
            "Log & Stone Cabins", "Tennessee", "1800", "Measured-Fit", "single_pen_cabin",
            ["Individual tulip-poplar hewn logs, chinking seams, and box-cornice trim simplified to monolithic timber walls"],
            [
                new("w1", "plan_width", "plan", 7.953, 1.0, "Sheet 1: 26'-1 1/8\""),
                new("w2", "plan_width", "elev", 7.938, 0.8, "Sheet 2: elevation check"),
                new("d1", "plan_depth", "elev", 6.350, 1.0, "Sheet 2: 20'-10\""),
                new("e1", "eave_height", "elev", 2.635, 1.0, "Sheet 2: 8'-7 3/4\""),
                new("r1", "ridge_height", "elev", 5.650, 1.0, "Sheet 2: 43.5° gable ridge"),
            ],
            ChimneyOverride: "east"),
    ];

    private static Dictionary<string, HabsBenchEntry> LoadBenchPack(string path)
    {
        var dict = new Dictionary<string, HabsBenchEntry>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return dict;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (!doc.RootElement.TryGetProperty("buildings", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return dict;
        foreach (var el in arr.EnumerateArray())
        {
            string id = el.GetProperty("building_id").GetString() ?? "";
            string split = el.GetProperty("split").GetString() ?? "";
            string title = el.GetProperty("title").GetString() ?? id;
            string prompt = el.GetProperty("prompt_text").GetString() ?? "";
            if (!string.IsNullOrEmpty(id))
                dict[id] = new HabsBenchEntry(id, split, title, prompt);
        }
        return dict;
    }

    private static string ExtractMetaSection(string promptText)
    {
        int idx = promptText.IndexOf("ocr_excerpt:", StringComparison.OrdinalIgnoreCase);
        return idx >= 0 ? promptText[..idx] : promptText;
    }

    private static string ExtractOcrSection(string promptText)
    {
        int idx = promptText.IndexOf("ocr_excerpt:", StringComparison.OrdinalIgnoreCase);
        return idx >= 0 ? promptText[(idx + "ocr_excerpt:".Length)..] : "";
    }

    private static string Sha256Hex(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
