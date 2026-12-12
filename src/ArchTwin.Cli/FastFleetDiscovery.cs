using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using ArchTwin.Core;
using Microsoft.Data.Sqlite;

namespace ArchTwin.Cli;

/// <summary>
/// Slice D1C: Ultra-fast, resumable, multi-seat local sovereign GPU fleet discovery classifier
/// and Primitive ROI Scorecard generator ($0.00 cloud cost).
/// </summary>
public static class FastFleetDiscovery
{
    private const string DoorFleetStateUrl = "http://127.0.0.1:8710/v1/platform/fleet-state";
    private const string DoorChatUrl = "http://127.0.0.1:8710/v1/chat/completions";
    private const int FullLocMeasuredBaseline = 15600;
    private const int MaxSlotsPerSeat = 8;
    private const int CooldownErrorThreshold = 3;
    private const int CooldownSeconds = 30;
    private const int ProgressInterval = 50;

    // Byte-identical constant across all items to maximize vLLM Automatic Prefix Caching (APC) hit rate (~100%).
    private const string SystemPrompt = """
        You are a historic architectural CAD classifier for Library of Congress HABS/HAER/HALS records.
        Return ONLY ONE minified JSON object (no markdown, no explanation, no extra keys):
        {"a":"<archetype>","c":"<category>","r":"<roof>","lm":"<mat>","um":"<mat>","rm":"<mat>","w":<num>,"d":<num>,"e":<num>,"rh":<num>,"x":"<complexity>","g":["<tag>"]}
        Estimate realistic w,d,e,rh meters and x complexity tailored to THIS specific building (use real JSON numbers, never quoted strings).
        Enums:
        a: lighthouse|octagon_house|round_barn|courthouse|mansard_mansion|victorian_turret|church|covered_bridge|truss_bridge|fort|industrial_mill|railroad_depot|grand_estate|civic_hall|barn|cabin|rowhouse|standard
        c: Lighthouses & Towers|Octagon & Round|Civic & Domes|Mansions & Victorian|Churches & Steeples|Barns & Mills|Bridges & Engineering|Forts & Military|Industrial & Civil|Cabins & Cottages
        r: gable|gambrel|hip|mansard|dome|flat
        lm,um,rm (lower wall, upper wall, roof material): timber|log|stone|brick|concrete|shingle|slate|metal|painted_clapboard|barn_red|limestone|copper_patina|terracotta|wrought_iron
        w,d,e,rh (meters, JSON numbers): w=4..60, d=4..50, e=2.4..25, rh>=e+0.5
        x: Standard|Compound|Extravagant
        g: 0 to 4 tags from ONLY these 12 missing-geometry primitives that a simple box/gable/cylinder/dome CAD compiler CANNOT faithfully build for THIS specific structure:
        - polygon_wall_loop: non-rectangular L/T/U/H/polygonal wing footprint
        - arch_extrusion: masonry arches, Gothic pointed windows, vaulted naves, arched bridge spans
        - truss_web: open steel/timber diagonal bridge or roof trusses (Pratt, Howe, Warren, Burr, lattice)
        - curved_mansard: concave/convex bell-cast mansard, flared gambrel, curved eaves
        - onion_or_ribbed_dome: onion/ribbed Baroque dome, multi-tier steeple or lantern
        - spiral_interior: spiral lighthouse stairs, rotunda galleries, multi-tier theater/civic interior
        - battered_grade: battered sloping walls, hillside/stepped terraced foundation
        - cantilever_deck: cantilevered terraces, overhanging balconies, projecting piers/docks
        - cruciform_plan: cross-shaped nave + transept + apse church/cathedral plan
        - ornate_arcade: multi-bay colonnades, arcaded loggias, double-tier verandas, balustrades
        - fort_bastion: masonry ramparts, star/polygonal bastions, casemates, gun embrasures
        - industrial_machinery: waterwheels, cranes, kilns, blast furnaces, canal locks, dams, heavy rigs
        Output ONLY the single-line minified JSON object.
        """;

    private static readonly HashSet<string> ValidArchetypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "lighthouse", "octagon_house", "round_barn", "courthouse", "mansard_mansion",
        "victorian_turret", "church", "covered_bridge", "truss_bridge", "fort",
        "industrial_mill", "railroad_depot", "grand_estate", "civic_hall",
        "barn", "cabin", "rowhouse", "standard",
    };

    private static readonly string[] ValidCategories =
    [
        "Lighthouses & Towers",
        "Octagon & Round",
        "Civic & Domes",
        "Mansions & Victorian",
        "Churches & Steeples",
        "Barns & Mills",
        "Bridges & Engineering",
        "Forts & Military",
        "Industrial & Civil",
        "Cabins & Cottages",
    ];

    private static readonly Dictionary<string, string> CategoryLookup =
        ValidCategories.ToDictionary(c => c, c => c, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> ArchetypeDefaultCategory = new(StringComparer.OrdinalIgnoreCase)
    {
        ["lighthouse"] = "Lighthouses & Towers",
        ["octagon_house"] = "Octagon & Round",
        ["round_barn"] = "Octagon & Round",
        ["courthouse"] = "Civic & Domes",
        ["civic_hall"] = "Civic & Domes",
        ["mansard_mansion"] = "Mansions & Victorian",
        ["victorian_turret"] = "Mansions & Victorian",
        ["grand_estate"] = "Mansions & Victorian",
        ["rowhouse"] = "Mansions & Victorian",
        ["church"] = "Churches & Steeples",
        ["barn"] = "Barns & Mills",
        ["industrial_mill"] = "Barns & Mills",
        ["covered_bridge"] = "Bridges & Engineering",
        ["truss_bridge"] = "Bridges & Engineering",
        ["fort"] = "Forts & Military",
        ["railroad_depot"] = "Industrial & Civil",
        ["cabin"] = "Cabins & Cottages",
        ["standard"] = "Cabins & Cottages",
    };

    private static readonly HashSet<string> AllowedMaterials = new(StringComparer.OrdinalIgnoreCase)
    {
        MaterialClass.Timber,
        MaterialClass.Log,
        MaterialClass.Stone,
        MaterialClass.Brick,
        MaterialClass.Concrete,
        MaterialClass.Shingle,
        MaterialClass.Slate,
        MaterialClass.Metal,
        MaterialClass.PaintedClapboard,
        MaterialClass.BarnRed,
        MaterialClass.Limestone,
        MaterialClass.CopperPatina,
        MaterialClass.Terracotta,
        MaterialClass.WroughtIron,
    };

    private sealed record TicketBlueprint(string ModuleFile, string Title, string ContractSummary);

    private static readonly Dictionary<string, TicketBlueprint> TicketBlueprints = new(StringComparer.OrdinalIgnoreCase)
    {
        ["polygon_wall_loop"] = new(
            "src/ArchTwin.Core/PolygonWallLoopBuilder.cs",
            "Arbitrary Closed-Polygon Wall & Roof Perimeter Emitter",
            "Extrude watertight closed 2D metric wall loops (L/T/U/H/octagonal wings) with mitered exterior/interior corners, ear-clipped floor slabs, and hip/gable ridge decomposition."),
        ["arch_extrusion"] = new(
            "src/ArchTwin.Core/ArchExtrusionBuilder.cs",
            "Parametric Masonry Arch, Pointed Window & Barrel Vault Emitter",
            "Generate semicircular, segmental, and Gothic pointed arch extrusions with voussoir trim, arched spandrels, recessed openings, and vaulted nave ceilings."),
        ["truss_web"] = new(
            "src/ArchTwin.Core/TrussWebBuilder.cs",
            "Open Steel & Timber Diagonal Truss Web Emitter",
            "Emit parametric Pratt, Howe, Warren, Burr-arch, and Town-lattice truss spans with top/bottom chords, diagonal/vertical web members, portal bracing, and deck stringers."),
        ["curved_mansard"] = new(
            "src/ArchTwin.Core/CurvedMansardBuilder.cs",
            "Bell-Cast / Concave-Convex Mansard & Flared Eave Emitter",
            "Swept multi-segment curved mansard profiles with cornice moldings, mitered hip corners, flat crown deck, and dormer wall cutouts."),
        ["onion_or_ribbed_dome"] = new(
            "src/ArchTwin.Core/RibbedDomeBuilder.cs",
            "Ribbed Baroque, Onion Dome & Multi-Tier Steeple Emitter",
            "Lathe-revolved multi-profile domes with structural standing-seam ribs, drum colonettes, stacked belfry tiers, and lantern finials."),
        ["spiral_interior"] = new(
            "src/ArchTwin.Core/SpiralInteriorBuilder.cs",
            "Helical Spiral Staircase & Rotunda Gallery Emitter",
            "Generate central-newel spiral stair treads, landings, helical handrails, and circular gallery decks inside lighthouses and civic rotundas."),
        ["battered_grade"] = new(
            "src/ArchTwin.Core/BatteredGradeBuilder.cs",
            "Battered Sloping Wall & Stepped Hillside Foundation Emitter",
            "Emit tapered/battered masonry walls, sloped grade plinths, retaining abutments, and stepped multi-level foundation courses."),
        ["cantilever_deck"] = new(
            "src/ArchTwin.Core/CantileverDeckBuilder.cs",
            "Cantilevered Terrace, Balcony & Projecting Pier Emitter",
            "Generate overhanging slabs with bracketed corbels/beams, perimeter railings, and supported/cantilevered dock or veranda decks."),
        ["cruciform_plan"] = new(
            "src/ArchTwin.Core/CruciformPlanBuilder.cs",
            "Cruciform Nave + Transept + Apse Compound Massing Emitter",
            "Compose intersecting nave and transept gables with crossing valley geometry, polygonal apse termination, and integrated bell tower."),
        ["ornate_arcade"] = new(
            "src/ArchTwin.Core/OrnateArcadeBuilder.cs",
            "Multi-Bay Colonnade, Arcaded Loggia & Double-Tier Veranda Emitter",
            "Emit rhythmic multi-bay columned/arched facades, entablatures, double-height verandas, and turned balustrade panels."),
        ["fort_bastion"] = new(
            "src/ArchTwin.Core/FortBastionBuilder.cs",
            "Star/Polygonal Masonry Rampart, Casemate & Embrasure Emitter",
            "Generate battered curtain walls, projecting angular bastions, parapet banquettes, vaulted casemates, and splayed gun embrasures."),
        ["industrial_machinery"] = new(
            "src/ArchTwin.Core/IndustrialMachineryBuilder.cs",
            "Historic Industrial Rig, Waterwheel, Kiln & Lock Chamber Emitter",
            "Parametric geometric assemblies for overshot/undershot waterwheels, timber/steel cranes, masonry kilns, canal locks, and spillway dams."),
    };

    private sealed record QueueItem(
        string ItemId,
        string SurveyId,
        string Collection,
        string Title,
        string StateRegion,
        string YearBuilt,
        string Description,
        string SubjectsJson,
        int SheetCount,
        int PhotoCount,
        string Tier,
        string RuleArchetype,
        string RuleRoof,
        string RuleMaterial,
        int PriorityRank);

    private sealed class WorkItem(QueueItem item)
    {
        public QueueItem Item { get; } = item;
        public int TransportAttempts;
        public string? LastFailedSeat;
    }

    private sealed record ParsedSpec(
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
        IReadOnlyList<string> MissingPrimitives,
        string NormalizedSpecJson);

    private sealed record StoredSpecRow(
        string ItemId,
        string Title,
        string SurveyId,
        string Collection,
        string StateRegion,
        int SheetCount,
        int PriorityRank,
        string Seat,
        long ElapsedMs,
        int OutputTokens,
        string Archetype,
        string Category,
        string RoofForm,
        double WidthM,
        double DepthM,
        double EaveM,
        double RidgeM,
        string Complexity,
        IReadOnlyList<string> MissingPrimitives);

    private sealed class LiveSeatState
    {
        private readonly object _lock = new();
        private int _consecutiveTransportErrors;
        private DateTime _cooldownUntilUtc = DateTime.MinValue;

        public string Name { get; }
        public string Host { get; }
        public int ParallelSlots { get; }
        public int WorkerCap { get; }
        public double DecodeTokS { get; }
        public SemaphoreSlim Gate { get; }

        public int Succeeded;
        public int ParseFailures;
        public int TransportFailures;
        public long TotalElapsedMs;
        public long TotalOutputTokens;

        public LiveSeatState(string name, string host, int parallelSlots, double decodeTokS)
        {
            Name = name;
            Host = host;
            ParallelSlots = parallelSlots;
            WorkerCap = Math.Clamp(parallelSlots, 1, MaxSlotsPerSeat);
            DecodeTokS = decodeTokS;
            Gate = new SemaphoreSlim(WorkerCap, WorkerCap);
        }

        public bool IsCoolingDown()
        {
            lock (_lock) return DateTime.UtcNow < _cooldownUntilUtc;
        }

        public void RecordSuccess(long elapsedMs, int outputTokens)
        {
            lock (_lock)
            {
                _consecutiveTransportErrors = 0;
                _cooldownUntilUtc = DateTime.MinValue;
            }
            Interlocked.Increment(ref Succeeded);
            Interlocked.Add(ref TotalElapsedMs, elapsedMs);
            Interlocked.Add(ref TotalOutputTokens, outputTokens);
        }

        public void RecordParseFailure()
        {
            // HTTP 200 succeeded, so transport health is intact.
            lock (_lock) _consecutiveTransportErrors = 0;
            Interlocked.Increment(ref ParseFailures);
        }

        public bool RecordTransportFailure()
        {
            Interlocked.Increment(ref TransportFailures);
            lock (_lock)
            {
                _consecutiveTransportErrors++;
                if (_consecutiveTransportErrors >= CooldownErrorThreshold)
                {
                    _cooldownUntilUtc = DateTime.UtcNow.AddSeconds(CooldownSeconds);
                    // Keep at threshold - 1 so a still-dead seat re-cools quickly after probe,
                    // while any successful call resets it cleanly to 0.
                    _consecutiveTransportErrors = CooldownErrorThreshold - 1;
                    return true;
                }
                return false;
            }
        }
    }

    private enum CallOutcomeKind { Success, ParseError, TransportError }

    private sealed record CallOutcome(
        CallOutcomeKind Kind,
        ParsedSpec? Spec,
        long ElapsedMs,
        int OutputTokens,
        string? Error);

    public static async Task<int> RunAsync(
        string dbPath = DiscoveryStore.DefaultDbPath,
        int limit = 500,
        string reportPath = "docs/PRIMITIVE-ROI-SCORECARD.md")
    {
        if (limit < 0) limit = 0;

        using var conn = DiscoveryStore.Open(dbPath);
        object dbLock = new();

        int existingCount = QueryScalarInt(conn, "SELECT COUNT(*) FROM fleet_specs");
        int totalMeasuredInDb = QueryScalarInt(
            conn,
            "SELECT COUNT(*) FROM loc_items WHERE has_measured_drawings = 1 AND is_non_structure = 0");
        int remainingBudget = Math.Max(0, limit - existingCount);

        var queue = remainingBudget > 0
            ? LoadPriorityQueue(conn, remainingBudget)
            : [];

        Console.WriteLine(
            $"[discover-fleet] DB={dbPath} | measured_structures={totalMeasuredInDb:N0} | existing_fleet_specs={existingCount} | target_limit={limit} | queued_this_run={queue.Count}");

        long runWallClockMs = 0;
        int succeededThisRun = 0;
        int failedThisRun = 0;
        int parseRetriesThisRun = 0;
        int transportRetriesThisRun = 0;
        List<LiveSeatState> liveSeats = [];

        if (queue.Count > 0)
        {
            string token = LoadDoorBearerToken();
            using var handler = new SocketsHttpHandler
            {
                MaxConnectionsPerServer = 64,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(10),
            };
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            http.DefaultRequestHeaders.Add("X-Hearth-Workload-Class", "bulk_evolution");

            liveSeats = await DiscoverLiveSeatsAsync(http);
            if (liveSeats.Count == 0)
            {
                Console.Error.WriteLine("[discover-fleet] ERROR: No online LLM seats discovered from Door /v1/platform/fleet-state.");
                return 2;
            }

            int totalSlots = liveSeats.Sum(s => s.WorkerCap);
            string seatSummary = string.Join(", ", liveSeats.Select(s => $"{s.Name}({s.WorkerCap})"));
            Console.WriteLine($"[discover-fleet] Live GPU seats ({liveSeats.Count}, {totalSlots} concurrent slots): {seatSummary}");

            var channel = Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions
            {
                SingleReader = false,
                SingleWriter = false,
            });
            foreach (var item in queue)
                channel.Writer.TryWrite(new WorkItem(item));

            int remaining = queue.Count;
            int maxTransportAttempts = Math.Max(4, liveSeats.Count * 2);
            int targetDenominator = existingCount + queue.Count;
            var runSw = Stopwatch.StartNew();

            var workerTasks = new List<Task>(totalSlots);
            try
            {
                int maxCap = liveSeats.Max(s => s.WorkerCap);
                for (int slot = 0; slot < maxCap; slot++)
                {
                    foreach (var seat in liveSeats)
                    {
                        if (slot >= seat.WorkerCap) continue;
                        var capturedSeat = seat;
                        workerTasks.Add(Task.Run(async () =>
                        {
                            while (Volatile.Read(ref remaining) > 0)
                            {
                                if (capturedSeat.IsCoolingDown())
                                {
                                    await Task.Delay(250);
                                    continue;
                                }

                                if (!channel.Reader.TryRead(out var work))
                                {
                                    bool canRead = await channel.Reader.WaitToReadAsync();
                                    if (!canRead) break;
                                    continue;
                                }

                                if (capturedSeat.IsCoolingDown())
                                {
                                    channel.Writer.TryWrite(work);
                                    await Task.Delay(100);
                                    continue;
                                }

                                if (work.LastFailedSeat == capturedSeat.Name && HasOtherHealthySeat(liveSeats, capturedSeat.Name))
                                {
                                    channel.Writer.TryWrite(work);
                                    await Task.Delay(50);
                                    continue;
                                }

                                var outcome = await ExecuteOnSeatAsync(http, capturedSeat, work.Item);

                                if (outcome.Kind == CallOutcomeKind.Success && outcome.Spec is not null)
                                {
                                    capturedSeat.RecordSuccess(outcome.ElapsedMs, outcome.OutputTokens);
                                    PersistSpec(conn, dbLock, work.Item.ItemId, capturedSeat.Name, outcome.ElapsedMs, outcome.OutputTokens, outcome.Spec);
                                    int doneNow = Interlocked.Increment(ref succeededThisRun);
                                    MaybeLogProgress(existingCount + doneNow, targetDenominator, doneNow, runSw.Elapsed, liveSeats, doneNow == queue.Count);
                                    if (Interlocked.Decrement(ref remaining) == 0)
                                        channel.Writer.TryComplete();
                                    continue;
                                }

                                if (outcome.Kind == CallOutcomeKind.ParseError)
                                {
                                    capturedSeat.RecordParseFailure();
                                    var retrySeat = PickParseRetrySeat(liveSeats, capturedSeat.Name);
                                    if (retrySeat is not null)
                                    {
                                        Interlocked.Increment(ref parseRetriesThisRun);
                                        var retryOutcome = await ExecuteOnSeatAsync(http, retrySeat, work.Item);
                                        if (retryOutcome.Kind == CallOutcomeKind.Success && retryOutcome.Spec is not null)
                                        {
                                            retrySeat.RecordSuccess(retryOutcome.ElapsedMs, retryOutcome.OutputTokens);
                                            PersistSpec(conn, dbLock, work.Item.ItemId, retrySeat.Name, retryOutcome.ElapsedMs, retryOutcome.OutputTokens, retryOutcome.Spec);
                                            int doneNow = Interlocked.Increment(ref succeededThisRun);
                                            MaybeLogProgress(existingCount + doneNow, targetDenominator, doneNow, runSw.Elapsed, liveSeats, doneNow == queue.Count);
                                            if (Interlocked.Decrement(ref remaining) == 0)
                                                channel.Writer.TryComplete();
                                            continue;
                                        }

                                        if (retryOutcome.Kind == CallOutcomeKind.TransportError)
                                        {
                                            if (retrySeat.RecordTransportFailure())
                                            {
                                                Console.WriteLine(
                                                    $"[discover-fleet] [COOLDOWN] Seat {retrySeat.Name} hit {CooldownErrorThreshold} consecutive transport errors ({retryOutcome.Error}); cooling {CooldownSeconds}s.");
                                            }
                                            work.TransportAttempts++;
                                            work.LastFailedSeat = retrySeat.Name;
                                            if (work.TransportAttempts < maxTransportAttempts)
                                            {
                                                Interlocked.Increment(ref transportRetriesThisRun);
                                                if (AllSeatsCoolingDown(liveSeats)) await Task.Delay(1000);
                                                channel.Writer.TryWrite(work);
                                                continue;
                                            }
                                        }
                                        else
                                        {
                                            retrySeat.RecordParseFailure();
                                        }

                                        Interlocked.Increment(ref failedThisRun);
                                        Console.WriteLine(
                                            $"[discover-fleet] [FAIL] {work.Item.ItemId} JSON parse failed on {capturedSeat.Name} ({outcome.Error}) and retry {retrySeat.Name} ({retryOutcome.Error})");
                                        if (Interlocked.Decrement(ref remaining) == 0)
                                            channel.Writer.TryComplete();
                                        continue;
                                    }

                                    Interlocked.Increment(ref failedThisRun);
                                    Console.WriteLine(
                                        $"[discover-fleet] [FAIL] {work.Item.ItemId} JSON parse failed on sole seat {capturedSeat.Name}: {outcome.Error}");
                                    if (Interlocked.Decrement(ref remaining) == 0)
                                        channel.Writer.TryComplete();
                                    continue;
                                }

                                // Transport / HTTP 502 / 503 / 504 / timeout error: cool seat after 3 consecutive failures and re-route.
                                if (capturedSeat.RecordTransportFailure())
                                {
                                    Console.WriteLine(
                                        $"[discover-fleet] [COOLDOWN] Seat {capturedSeat.Name} hit {CooldownErrorThreshold} consecutive transport errors ({outcome.Error}); cooling {CooldownSeconds}s and routing to healthy seats.");
                                }

                                work.TransportAttempts++;
                                work.LastFailedSeat = capturedSeat.Name;
                                if (work.TransportAttempts < maxTransportAttempts)
                                {
                                    Interlocked.Increment(ref transportRetriesThisRun);
                                    if (AllSeatsCoolingDown(liveSeats)) await Task.Delay(1000);
                                    channel.Writer.TryWrite(work);
                                }
                                else
                                {
                                    Interlocked.Increment(ref failedThisRun);
                                    Console.WriteLine(
                                        $"[discover-fleet] [FAIL] {work.Item.ItemId} exhausted {work.TransportAttempts} transport attempts; last seat={capturedSeat.Name} ({outcome.Error})");
                                    if (Interlocked.Decrement(ref remaining) == 0)
                                        channel.Writer.TryComplete();
                                }
                            }
                        }));
                    }
                }

                await Task.WhenAll(workerTasks);
            }
            finally
            {
                foreach (var seat in liveSeats) seat.Gate.Dispose();
            }
            runSw.Stop();
            runWallClockMs = runSw.ElapsedMilliseconds;

            double runSec = Math.Max(0.001, runWallClockMs / 1000.0);
            double ips = succeededThisRun / runSec;
            double msPerItem = succeededThisRun > 0 ? runWallClockMs / (double)succeededThisRun : 0.0;
            Console.WriteLine(
                $"[discover-fleet] Run complete: {succeededThisRun}/{queue.Count} ok, {failedThisRun} failed, {parseRetriesThisRun} parse-retries, {transportRetriesThisRun} transport-retries | {runSec:F2}s | {ips:F2} items/s | {msPerItem:F0} ms/item | seats: {FormatSeatCounts(liveSeats)}");
        }
        else
        {
            Console.WriteLine($"[discover-fleet] Resume check: fleet_specs already holds {existingCount} >= limit {limit}; regenerating primitive_gap_counts & scorecard.");
        }

        // Aggregate across ALL rows in fleet_specs, update primitive_gap_counts, and write Markdown scorecard.
        var allSpecs = LoadAllStoredSpecs(conn);
        UpdatePrimitiveGapCounts(conn, dbLock, allSpecs);
        WriteScorecardMarkdown(
            reportPath,
            dbPath,
            totalMeasuredInDb,
            allSpecs,
            queue.Count,
            succeededThisRun,
            failedThisRun,
            parseRetriesThisRun,
            transportRetriesThisRun,
            runWallClockMs,
            liveSeats);

        Console.WriteLine($"[discover-fleet] Updated primitive_gap_counts (12 tags) and wrote scorecard: {reportPath} (total classified={allSpecs.Count})");
        return queue.Count > 0 && succeededThisRun == 0 ? 2 : 0;
    }

    private static async Task<List<LiveSeatState>> DiscoverLiveSeatsAsync(HttpClient http)
    {
        using var resp = await http.GetAsync(DoorFleetStateUrl);
        string body = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Door fleet-state HTTP {(int)resp.StatusCode}: {Truncate(body, 200)}");
        }

        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("seats", out var seatsEl) || seatsEl.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Door /v1/platform/fleet-state response missing 'seats' array.");

        var seats = new List<LiveSeatState>();
        foreach (var el in seatsEl.EnumerateArray())
        {
            string name = ReadString(el, "name", "");
            if (string.IsNullOrWhiteSpace(name)) continue;

            bool online = ReadBool(el, "online", false);
            if (!online) continue;

            string host = ReadString(el, "host", "");
            if (IsExcludedSeat(name, host)) continue;

            int parallelSlots = ReadInt(el, "parallelSlots", 0);
            int effectiveSlots = ReadInt(el, "effective_parallel_slots", parallelSlots);
            int usableSlots = effectiveSlots > 0 ? Math.Min(parallelSlots > 0 ? parallelSlots : effectiveSlots, effectiveSlots) : parallelSlots;
            if (usableSlots <= 0) continue;

            double rDecTokS = ReadDouble(el, "rDecTokS", 0.0);
            seats.Add(new LiveSeatState(name, host, usableSlots, rDecTokS));
        }

        // Fastest seats first for clean reporting and tie-breaking.
        seats.Sort((a, b) =>
        {
            int cmp = b.DecodeTokS.CompareTo(a.DecodeTokS);
            return cmp != 0 ? cmp : string.Compare(a.Name, b.Name, StringComparison.Ordinal);
        });
        return seats;
    }

    private static bool IsExcludedSeat(string name, string host)
    {
        if (name.Equals("omen-perception", StringComparison.OrdinalIgnoreCase)) return true;
        if (name.Contains("perception", StringComparison.OrdinalIgnoreCase)) return true;
        if (name.StartsWith("fx99", StringComparison.OrdinalIgnoreCase)) return true;
        if (host.Equals("fx99", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool HasOtherHealthySeat(List<LiveSeatState> seats, string excludeSeat) =>
        seats.Any(s => !s.Name.Equals(excludeSeat, StringComparison.Ordinal) && !s.IsCoolingDown());

    private static bool AllSeatsCoolingDown(List<LiveSeatState> seats) =>
        seats.All(s => s.IsCoolingDown());

    private static LiveSeatState? PickParseRetrySeat(List<LiveSeatState> seats, string failedSeat)
    {
        string[] preferred = ["omen-qwen4-35b", "am4-vllm"];
        foreach (string pref in preferred)
        {
            var match = seats.FirstOrDefault(s =>
                s.Name.Equals(pref, StringComparison.OrdinalIgnoreCase) &&
                !s.Name.Equals(failedSeat, StringComparison.OrdinalIgnoreCase) &&
                !s.IsCoolingDown());
            if (match is not null) return match;
        }

        return seats.FirstOrDefault(s =>
            !s.Name.Equals(failedSeat, StringComparison.OrdinalIgnoreCase) &&
            !s.IsCoolingDown());
    }

    private static async Task<CallOutcome> ExecuteOnSeatAsync(HttpClient http, LiveSeatState seat, QueueItem item)
    {
        await seat.Gate.WaitAsync();
        var sw = Stopwatch.StartNew();
        try
        {
            string userPrompt = BuildUserPrompt(item);
            var payload = new
            {
                model = seat.Name,
                messages = new object[]
                {
                    new { role = "system", content = SystemPrompt },
                    new { role = "user", content = userPrompt },
                },
                max_tokens = 240,
                temperature = 0.1,
                chat_template_kwargs = new { enable_thinking = false },
            };

            string body = JsonSerializer.Serialize(payload);
            using var req = new HttpRequestMessage(HttpMethod.Post, DoorChatUrl)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };

            using var resp = await http.SendAsync(req);
            string respText = await resp.Content.ReadAsStringAsync();
            sw.Stop();

            if (!resp.IsSuccessStatusCode)
            {
                bool isTransient = resp.StatusCode is HttpStatusCode.BadGateway
                    or HttpStatusCode.ServiceUnavailable
                    or HttpStatusCode.GatewayTimeout
                    or HttpStatusCode.TooManyRequests
                    or HttpStatusCode.RequestTimeout
                    or HttpStatusCode.InternalServerError;
                string err = $"HTTP {(int)resp.StatusCode}: {Truncate(respText, 140)}";
                return new CallOutcome(
                    isTransient ? CallOutcomeKind.TransportError : CallOutcomeKind.ParseError,
                    null,
                    sw.ElapsedMilliseconds,
                    0,
                    err);
            }

            try
            {
                using var doc = JsonDocument.Parse(respText);
                string? content = doc.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString();
                if (string.IsNullOrWhiteSpace(content))
                    return new CallOutcome(CallOutcomeKind.ParseError, null, sw.ElapsedMilliseconds, 0, "Empty message.content");

                int outTokens = ExtractCompletionTokens(doc.RootElement, content);
                var spec = ParseAndValidateSpec(item, content);
                return new CallOutcome(CallOutcomeKind.Success, spec, sw.ElapsedMilliseconds, outTokens, null);
            }
            catch (Exception ex)
            {
                return new CallOutcome(CallOutcomeKind.ParseError, null, sw.ElapsedMilliseconds, 0, Truncate(ex.Message, 160));
            }
        }
        catch (TaskCanceledException)
        {
            sw.Stop();
            return new CallOutcome(CallOutcomeKind.TransportError, null, sw.ElapsedMilliseconds, 0, "Request timeout");
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            return new CallOutcome(CallOutcomeKind.TransportError, null, sw.ElapsedMilliseconds, 0, Truncate(ex.Message, 140));
        }
        finally
        {
            seat.Gate.Release();
        }
    }

    private static int ExtractCompletionTokens(JsonElement root, string fallbackContent)
    {
        if (root.TryGetProperty("usage", out var usage) &&
            usage.ValueKind == JsonValueKind.Object &&
            usage.TryGetProperty("completion_tokens", out var ctEl) &&
            ctEl.ValueKind == JsonValueKind.Number &&
            ctEl.TryGetInt32(out int tokens) &&
            tokens > 0)
        {
            return tokens;
        }
        return Math.Max(1, fallbackContent.Length / 4);
    }

    private static string BuildUserPrompt(QueueItem item)
    {
        var sb = new StringBuilder(384);
        sb.Append("ID: ").Append(item.ItemId);
        if (!string.IsNullOrWhiteSpace(item.SurveyId)) sb.Append(" | Survey: ").Append(item.SurveyId);
        sb.Append(" | Coll: ").Append(item.Collection);
        sb.Append(" | State: ").Append(item.StateRegion);
        if (!string.IsNullOrWhiteSpace(item.YearBuilt)) sb.Append(" | Year: ").Append(item.YearBuilt);
        sb.AppendLine();

        sb.Append("Title: ").AppendLine(Truncate(item.Title.Replace('\n', ' ').Trim(), 180));
        sb.Append("Measured sheets: ").Append(item.SheetCount)
          .Append(" | Photos: ").Append(item.PhotoCount)
          .Append(" | Hints: arch=").Append(item.RuleArchetype)
          .Append(", roof=").Append(item.RuleRoof)
          .Append(", mat=").Append(item.RuleMaterial)
          .AppendLine();

        var subjects = ParseJsonStringArray(item.SubjectsJson);
        if (subjects.Count > 0)
        {
            sb.Append("Subjects: ").AppendLine(Truncate(string.Join(", ", subjects.Take(8)), 220));
        }

        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            string desc = item.Description.Replace('\r', ' ').Replace('\n', ' ').Trim();
            sb.Append("Desc: ").AppendLine(Truncate(desc, 360));
        }

        return sb.ToString();
    }

    private static ParsedSpec ParseAndValidateSpec(QueueItem item, string rawContent)
    {
        string jsonText = ExtractJsonObject(rawContent);
        using var doc = JsonDocument.Parse(jsonText);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Root JSON is not an object.");

        double rawW = ReadRequiredDouble(root, "w");
        double rawD = ReadRequiredDouble(root, "d");
        double rawE = ReadRequiredDouble(root, "e");
        double rawRh = ReadRequiredDouble(root, "rh");

        double w = Math.Round(Math.Clamp(rawW, 4.0, 60.0), 2);
        double d = Math.Round(Math.Clamp(rawD, 4.0, 50.0), 2);
        double eave = Math.Round(Math.Clamp(rawE, 2.4, 25.0), 2);
        double ridge = Math.Round(Math.Clamp(rawRh, eave + 0.5, Math.Max(eave + 20.0, 45.0)), 2);

        string archetype = NormalizeArchetype(ReadRequiredString(root, "a"), item.RuleArchetype);
        string category = NormalizeCategory(ReadString(root, "c", ""), archetype);
        string roofForm = NormalizeRoofForm(ReadRequiredString(root, "r"));
        string lowerMat = NormalizeMaterial(ReadRequiredString(root, "lm"), MaterialClass.Stone);
        string upperMat = NormalizeMaterial(ReadString(root, "um", lowerMat), lowerMat);
        string roofMat = NormalizeMaterial(ReadRequiredString(root, "rm"), MaterialClass.Slate);
        string complexity = NormalizeComplexity(ReadRequiredString(root, "x"));

        var missingPrimitives = ParseMissingPrimitives(root);

        string normalizedJson = JsonSerializer.Serialize(new
        {
            a = archetype,
            c = category,
            r = roofForm,
            lm = lowerMat,
            um = upperMat,
            rm = roofMat,
            w,
            d,
            e = eave,
            rh = ridge,
            x = complexity,
            g = missingPrimitives,
        });

        return new ParsedSpec(
            archetype, category, roofForm, lowerMat, upperMat, roofMat,
            w, d, eave, ridge, complexity, missingPrimitives, normalizedJson);
    }

    private static List<string> ParseMissingPrimitives(JsonElement root)
    {
        var tags = new List<string>(4);
        if (!root.TryGetProperty("g", out var gEl)) return tags;
        if (gEl.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Field 'g' must be a JSON array.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var el in gEl.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.String) continue;
            string norm = (el.GetString() ?? "").Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
            if (DiscoveryPrimitives.ValidSet.Contains(norm) && seen.Add(norm))
            {
                tags.Add(norm);
                if (tags.Count >= 4) break;
            }
        }
        return tags;
    }

    private static string ExtractJsonObject(string raw)
    {
        string text = raw.Trim();
        int thinkEnd = text.LastIndexOf("</think>", StringComparison.OrdinalIgnoreCase);
        if (thinkEnd >= 0) text = text[(thinkEnd + "</think>".Length)..].Trim();

        int first = text.IndexOf('{');
        int last = text.LastIndexOf('}');
        if (first < 0 || last <= first)
            throw new InvalidDataException($"No JSON object found in response: {Truncate(text, 100)}");
        return text[first..(last + 1)];
    }

    private static string NormalizeArchetype(string raw, string ruleFallback)
    {
        string a = raw.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        if (ValidArchetypes.Contains(a)) return a;
        if (a.Contains("lighthouse") || a.Contains("light_station")) return "lighthouse";
        if (a.Contains("octagon")) return "octagon_house";
        if (a.Contains("round_barn")) return "round_barn";
        if (a.Contains("courthouse") || a.Contains("capitol")) return "courthouse";
        if (a.Contains("mansard")) return "mansard_mansion";
        if (a.Contains("turret") || a.Contains("victorian") || a.Contains("queen_anne")) return "victorian_turret";
        if (a.Contains("church") || a.Contains("chapel") || a.Contains("cathedral") || a.Contains("meetinghouse")) return "church";
        if (a.Contains("covered_bridge")) return "covered_bridge";
        if (a.Contains("bridge") || a.Contains("viaduct") || a.Contains("aqueduct")) return "truss_bridge";
        if (a.Contains("fort") || a.Contains("battery") || a.Contains("armory")) return "fort";
        if (a.Contains("mill") || a.Contains("factory") || a.Contains("furnace") || a.Contains("kiln") || a.Contains("dam") || a.Contains("canal")) return "industrial_mill";
        if (a.Contains("depot") || a.Contains("station") || a.Contains("railroad")) return "railroad_depot";
        if (a.Contains("mansion") || a.Contains("estate") || a.Contains("plantation") || a.Contains("manor")) return "grand_estate";
        if (a.Contains("civic") || a.Contains("city_hall") || a.Contains("town_hall") || a.Contains("school") || a.Contains("library") || a.Contains("theater") || a.Contains("bank")) return "civic_hall";
        if (a.Contains("barn") || a.Contains("stable") || a.Contains("granary")) return "barn";
        if (a.Contains("cabin") || a.Contains("cottage")) return "cabin";
        if (a.Contains("rowhouse") || a.Contains("row_house") || a.Contains("townhouse")) return "rowhouse";

        string fb = ruleFallback.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        return ValidArchetypes.Contains(fb) ? fb : "standard";
    }

    private static string NormalizeCategory(string raw, string archetype)
    {
        string trimmed = raw.Trim();
        if (CategoryLookup.TryGetValue(trimmed, out string? exact)) return exact;

        string lower = trimmed.ToLowerInvariant();
        if (lower.Contains("lighthouse") || lower.Contains("tower")) return "Lighthouses & Towers";
        if (lower.Contains("octagon") || lower.Contains("round")) return "Octagon & Round";
        if (lower.Contains("civic") || lower.Contains("dome") || lower.Contains("courthouse")) return "Civic & Domes";
        if (lower.Contains("mansion") || lower.Contains("victorian") || lower.Contains("estate")) return "Mansions & Victorian";
        if (lower.Contains("church") || lower.Contains("steeple") || lower.Contains("chapel")) return "Churches & Steeples";
        if (lower.Contains("barn") || lower.Contains("mill")) return "Barns & Mills";
        if (lower.Contains("bridge") || lower.Contains("engineering")) return "Bridges & Engineering";
        if (lower.Contains("fort") || lower.Contains("military")) return "Forts & Military";
        if (lower.Contains("industrial") || lower.Contains("civil") || lower.Contains("depot")) return "Industrial & Civil";
        if (lower.Contains("cabin") || lower.Contains("cottage") || lower.Contains("house")) return "Cabins & Cottages";

        return ArchetypeDefaultCategory.TryGetValue(archetype, out string? defCat) ? defCat : "Cabins & Cottages";
    }

    private static string NormalizeRoofForm(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "gambrel" => "gambrel",
        "hip" or "hipped" => "hip",
        "mansard" => "mansard",
        "dome" or "domed" or "cupola" => "dome",
        "flat" or "shed" or "parapet" => "flat",
        _ => "gable",
    };

    private static string NormalizeComplexity(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "standard" or "simple" or "vernacular" => "Standard",
        "compound" or "moderate" or "complex" => "Compound",
        "extravagant" or "landmark" or "monumental" or "ornate" => "Extravagant",
        _ => "Compound",
    };

    private static string NormalizeMaterial(string raw, string fallback)
    {
        string key = raw.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        if (AllowedMaterials.Contains(key)) return key;
        if (key.Contains("clapboard") || key.Contains("painted") || key.Contains("siding")) return MaterialClass.PaintedClapboard;
        if (key.Contains("barn") || key.Contains("red")) return MaterialClass.BarnRed;
        if (key.Contains("limestone") || key.Contains("marble") || key.Contains("granite")) return MaterialClass.Limestone;
        if (key.Contains("copper") || key.Contains("patina") || key.Contains("verdigris")) return MaterialClass.CopperPatina;
        if (key.Contains("terra") || key.Contains("tile") || key.Contains("clay")) return MaterialClass.Terracotta;
        if (key.Contains("iron") || key.Contains("steel")) return MaterialClass.WroughtIron;
        if (key.Contains("brick") || key.Contains("masonry")) return MaterialClass.Brick;
        if (key.Contains("stone") || key.Contains("sandstone") || key.Contains("cobble")) return MaterialClass.Stone;
        if (key.Contains("concrete") || key.Contains("cement") || key.Contains("stucco") || key.Contains("plaster")) return MaterialClass.Concrete;
        if (key.Contains("slate")) return MaterialClass.Slate;
        if (key.Contains("shingle") || key.Contains("shake")) return MaterialClass.Shingle;
        if (key.Contains("metal") || key.Contains("tin") || key.Contains("zinc")) return MaterialClass.Metal;
        if (key.Contains("log")) return MaterialClass.Log;
        if (key.Contains("wood") || key.Contains("timber") || key.Contains("frame")) return MaterialClass.Timber;
        return fallback;
    }

    private static List<QueueItem> LoadPriorityQueue(SqliteConnection conn, int limit)
    {
        var items = new List<QueueItem>(Math.Min(limit, 4096));
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT item_id, survey_id, collection, title, state_region, year_built,
                   description, subjects_json, sheet_count, photo_count,
                   tier, rule_archetype, rule_roof, rule_material, priority_rank
            FROM loc_items
            WHERE has_measured_drawings = 1
              AND is_non_structure = 0
              AND item_id NOT IN (SELECT item_id FROM fleet_specs)
            ORDER BY CASE WHEN priority_rank > 0 THEN priority_rank ELSE 999999 END ASC,
                     sheet_count DESC,
                     item_id ASC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", limit);

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            items.Add(new QueueItem(
                ItemId: r.GetString(0),
                SurveyId: r.GetString(1),
                Collection: r.GetString(2),
                Title: r.GetString(3),
                StateRegion: r.GetString(4),
                YearBuilt: r.GetString(5),
                Description: r.GetString(6),
                SubjectsJson: r.GetString(7),
                SheetCount: r.GetInt32(8),
                PhotoCount: r.GetInt32(9),
                Tier: r.GetString(10),
                RuleArchetype: r.GetString(11),
                RuleRoof: r.GetString(12),
                RuleMaterial: r.GetString(13),
                PriorityRank: r.GetInt32(14)));
        }
        return items;
    }

    private static void PersistSpec(
        SqliteConnection conn,
        object dbLock,
        string itemId,
        string seat,
        long elapsedMs,
        int outputTokens,
        ParsedSpec spec)
    {
        string missingJson = JsonSerializer.Serialize(spec.MissingPrimitives);
        string utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                lock (dbLock)
                {
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = """
                        INSERT INTO fleet_specs (
                            item_id, seat, elapsed_ms, output_tokens, archetype, category, roof_form,
                            lower_mat, upper_mat, roof_mat, width_m, depth_m, eave_m, ridge_m,
                            complexity, missing_primitives_json, spec_json, classified_utc
                        ) VALUES (
                            $id, $seat, $ms, $tok, $arch, $cat, $roof,
                            $lm, $um, $rm, $w, $d, $e, $rh,
                            $cx, $miss, $spec, $utc
                        )
                        ON CONFLICT(item_id) DO UPDATE SET
                            seat = excluded.seat,
                            elapsed_ms = excluded.elapsed_ms,
                            output_tokens = excluded.output_tokens,
                            archetype = excluded.archetype,
                            category = excluded.category,
                            roof_form = excluded.roof_form,
                            lower_mat = excluded.lower_mat,
                            upper_mat = excluded.upper_mat,
                            roof_mat = excluded.roof_mat,
                            width_m = excluded.width_m,
                            depth_m = excluded.depth_m,
                            eave_m = excluded.eave_m,
                            ridge_m = excluded.ridge_m,
                            complexity = excluded.complexity,
                            missing_primitives_json = excluded.missing_primitives_json,
                            spec_json = excluded.spec_json,
                            classified_utc = excluded.classified_utc;
                        """;
                    cmd.Parameters.AddWithValue("$id", itemId);
                    cmd.Parameters.AddWithValue("$seat", seat);
                    cmd.Parameters.AddWithValue("$ms", elapsedMs);
                    cmd.Parameters.AddWithValue("$tok", outputTokens);
                    cmd.Parameters.AddWithValue("$arch", spec.Archetype);
                    cmd.Parameters.AddWithValue("$cat", spec.Category);
                    cmd.Parameters.AddWithValue("$roof", spec.RoofForm);
                    cmd.Parameters.AddWithValue("$lm", spec.LowerMat);
                    cmd.Parameters.AddWithValue("$um", spec.UpperMat);
                    cmd.Parameters.AddWithValue("$rm", spec.RoofMat);
                    cmd.Parameters.AddWithValue("$w", spec.WidthM);
                    cmd.Parameters.AddWithValue("$d", spec.DepthM);
                    cmd.Parameters.AddWithValue("$e", spec.EaveM);
                    cmd.Parameters.AddWithValue("$rh", spec.RidgeM);
                    cmd.Parameters.AddWithValue("$cx", spec.Complexity);
                    cmd.Parameters.AddWithValue("$miss", missingJson);
                    cmd.Parameters.AddWithValue("$spec", spec.NormalizedSpecJson);
                    cmd.Parameters.AddWithValue("$utc", utc);
                    cmd.ExecuteNonQuery();
                }
                return;
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6 && attempt < 4)
            {
                Thread.Sleep(150 * (attempt + 1));
            }
        }
    }

    private static List<StoredSpecRow> LoadAllStoredSpecs(SqliteConnection conn)
    {
        var rows = new List<StoredSpecRow>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT f.item_id,
                   COALESCE(l.title, f.item_id),
                   COALESCE(l.survey_id, ''),
                   COALESCE(l.collection, 'HABS'),
                   COALESCE(l.state_region, 'USA'),
                   COALESCE(l.sheet_count, 0),
                   COALESCE(l.priority_rank, 0),
                   f.seat,
                   f.elapsed_ms,
                   f.output_tokens,
                   f.archetype,
                   f.category,
                   f.roof_form,
                   f.width_m,
                   f.depth_m,
                   f.eave_m,
                   f.ridge_m,
                   f.complexity,
                   f.missing_primitives_json
            FROM fleet_specs f
            LEFT JOIN loc_items l ON l.item_id = f.item_id
            ORDER BY CASE WHEN COALESCE(l.priority_rank, 0) > 0 THEN l.priority_rank ELSE 999999 END ASC,
                     COALESCE(l.sheet_count, 0) DESC,
                     f.item_id ASC;
            """;

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var rawTags = ParseJsonStringArray(r.GetString(18))
                .Select(t => t.Trim().ToLowerInvariant())
                .Where(t => DiscoveryPrimitives.ValidSet.Contains(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            rows.Add(new StoredSpecRow(
                ItemId: r.GetString(0),
                Title: r.GetString(1),
                SurveyId: r.GetString(2),
                Collection: r.GetString(3),
                StateRegion: r.GetString(4),
                SheetCount: r.GetInt32(5),
                PriorityRank: r.GetInt32(6),
                Seat: r.GetString(7),
                ElapsedMs: r.GetInt64(8),
                OutputTokens: r.GetInt32(9),
                Archetype: r.GetString(10),
                Category: r.GetString(11),
                RoofForm: r.GetString(12),
                WidthM: r.GetDouble(13),
                DepthM: r.GetDouble(14),
                EaveM: r.GetDouble(15),
                RidgeM: r.GetDouble(16),
                Complexity: r.GetString(17),
                MissingPrimitives: rawTags));
        }
        return rows;
    }

    private sealed record PrimitiveAggregate(
        string Tag,
        int HitCount,
        double PctOfClassified,
        List<StoredSpecRow> Exemplars);

    private static List<PrimitiveAggregate> ComputePrimitiveAggregates(List<StoredSpecRow> specs)
    {
        var map = DiscoveryPrimitives.All.ToDictionary(
            t => t,
            _ => new List<StoredSpecRow>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var row in specs)
        {
            foreach (string tag in row.MissingPrimitives)
            {
                if (map.TryGetValue(tag, out var list))
                    list.Add(row);
            }
        }

        int n = specs.Count;
        var result = new List<PrimitiveAggregate>(DiscoveryPrimitives.All.Length);
        foreach (string tag in DiscoveryPrimitives.All)
        {
            var hits = map[tag];
            double pct = n > 0 ? Math.Round(100.0 * hits.Count / n, 2) : 0.0;
            // Rows are already sorted by priority_rank ASC, sheet_count DESC.
            var exemplars = hits.Take(5).ToList();
            result.Add(new PrimitiveAggregate(tag, hits.Count, pct, exemplars));
        }

        result.Sort((a, b) =>
        {
            int cmp = b.HitCount.CompareTo(a.HitCount);
            return cmp != 0 ? cmp : string.Compare(a.Tag, b.Tag, StringComparison.Ordinal);
        });
        return result;
    }

    private static void UpdatePrimitiveGapCounts(SqliteConnection conn, object dbLock, List<StoredSpecRow> specs)
    {
        var aggregates = ComputePrimitiveAggregates(specs);
        string utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        lock (dbLock)
        {
            using var tx = conn.BeginTransaction();
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO primitive_gap_counts (
                    primitive_tag, hit_count, pct_of_classified, example_ids_json, updated_utc
                ) VALUES ($tag, $cnt, $pct, $ex, $utc)
                ON CONFLICT(primitive_tag) DO UPDATE SET
                    hit_count = excluded.hit_count,
                    pct_of_classified = excluded.pct_of_classified,
                    example_ids_json = excluded.example_ids_json,
                    updated_utc = excluded.updated_utc;
                """;
            var pTag = cmd.Parameters.Add("$tag", SqliteType.Text);
            var pCnt = cmd.Parameters.Add("$cnt", SqliteType.Integer);
            var pPct = cmd.Parameters.Add("$pct", SqliteType.Real);
            var pEx = cmd.Parameters.Add("$ex", SqliteType.Text);
            var pUtc = cmd.Parameters.Add("$utc", SqliteType.Text);

            foreach (var agg in aggregates)
            {
                pTag.Value = agg.Tag;
                pCnt.Value = agg.HitCount;
                pPct.Value = agg.PctOfClassified;
                pEx.Value = JsonSerializer.Serialize(agg.Exemplars.Select(e => e.ItemId).ToList());
                pUtc.Value = utc;
                cmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
    }

    private static void WriteScorecardMarkdown(
        string reportPath,
        string dbPath,
        int totalMeasuredInDb,
        List<StoredSpecRow> allSpecs,
        int queuedThisRun,
        int succeededThisRun,
        int failedThisRun,
        int parseRetriesThisRun,
        int transportRetriesThisRun,
        long runWallClockMs,
        List<LiveSeatState> liveSeats)
    {
        var aggregates = ComputePrimitiveAggregates(allSpecs);
        int totalClassified = allSpecs.Count;
        string utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        int dbProjectionBase = Math.Max(totalMeasuredInDb, totalClassified);

        double sustainedIps = 0.0;
        double sustainedMsPerItem = 0.0;
        if (succeededThisRun > 0 && runWallClockMs > 0)
        {
            sustainedIps = succeededThisRun / (runWallClockMs / 1000.0);
            sustainedMsPerItem = runWallClockMs / (double)succeededThisRun;
        }
        else if (totalClassified > 0)
        {
            // Fallback for resume-only regeneration: estimate from stored per-request avg latency and 24-slot concurrency.
            double avgReqMs = allSpecs.Average(s => Math.Max(1.0, s.ElapsedMs));
            int distinctSeats = Math.Max(1, allSpecs.Select(s => s.Seat).Distinct(StringComparer.Ordinal).Count());
            sustainedIps = Math.Min(32, distinctSeats * 6) / (avgReqMs / 1000.0);
            sustainedMsPerItem = sustainedIps > 0 ? 1000.0 / sustainedIps : avgReqMs;
        }

        double runSuccessRate = queuedThisRun > 0
            ? 100.0 * succeededThisRun / queuedThisRun
            : (totalClassified > 0 ? 100.0 : 0.0);

        var sb = new StringBuilder(8192);
        sb.AppendLine("# ArchTwin Primitive ROI Scorecard — Sovereign GPU Fleet Discovery");
        sb.AppendLine();
        sb.AppendLine($"- **Generated (UTC):** `{utc}`");
        sb.AppendLine($"- **Source SQLite DB:** `{dbPath}`");
        sb.AppendLine($"- **Total Classified Measured Structures (`fleet_specs`):** **{totalClassified:N0}**");
        sb.AppendLine($"- **Measured-Drawing Structures Currently in DB:** **{totalMeasuredInDb:N0}** (full LoC HABS/HAER/HALS measured corpus baseline: **~{FullLocMeasuredBaseline:N0}**)");
        sb.AppendLine($"- **Cloud API Spend:** **`$0.00`** (100% local sovereign HEARTH GPU fleet via Door `:8710`, `X-Hearth-Workload-Class: bulk_evolution`)");
        sb.AppendLine();

        // Section 1: Live Silicon Throughput Receipt
        sb.AppendLine("## 1. Live Silicon Throughput Receipt");
        sb.AppendLine();
        sb.AppendLine("| Metric | Value |");
        sb.AppendLine("| --- | --- |");
        if (queuedThisRun > 0)
        {
            int totalSlots = liveSeats.Sum(s => s.WorkerCap);
            sb.AppendLine($"| Items Classified This Run | **{succeededThisRun:N0} / {queuedThisRun:N0}** ({runSuccessRate:F1}% success, {failedThisRun} honest failures) |");
            sb.AppendLine($"| Retries (Parse / Transport) | {parseRetriesThisRun} / {transportRetriesThisRun} |");
            sb.AppendLine($"| Live GPU Concurrency | **{liveSeats.Count} seats / {totalSlots} parallel slots** |");
            sb.AppendLine($"| Run Wall-Clock Time | **{runWallClockMs / 1000.0:F2} s** |");
            sb.AppendLine($"| Sustained Fleet Throughput | **{sustainedIps:F2} items/sec** (**{sustainedMsPerItem:F0} ms/item**) |");
        }
        else
        {
            sb.AppendLine($"| Run Mode | Resumed from existing `{totalClassified:N0}` rows in `fleet_specs` (0 new calls needed) |");
            sb.AppendLine($"| Estimated Fleet Throughput | **{sustainedIps:F2} items/sec** (**{sustainedMsPerItem:F0} ms/item**) |");
        }

        if (sustainedIps > 0)
        {
            string fullLocEta = FormatDuration(FullLocMeasuredBaseline / sustainedIps);
            string dbEta = FormatDuration(dbProjectionBase / sustainedIps);
            sb.AppendLine($"| Extrapolated Wall-Clock for Full ~{FullLocMeasuredBaseline:N0} LoC Measured Structures | **{fullLocEta}** at **`$0.00` cloud cost** |");
            if (totalMeasuredInDb > 0 && totalMeasuredInDb != FullLocMeasuredBaseline)
            {
                sb.AppendLine($"| Extrapolated Wall-Clock for Current DB ({totalMeasuredInDb:N0} Measured Structures) | **{dbEta}** at **`$0.00` cloud cost** |");
            }
        }
        sb.AppendLine();

        // Per-seat receipt table (over all rows in fleet_specs)
        sb.AppendLine("### Per-Seat Silicon Breakdown (`fleet_specs`)");
        sb.AppendLine();
        sb.AppendLine("| Seat | Classified | Share | Avg Latency (ms) | Avg Out Tokens | Total Out Tokens | Effective Stream tok/s |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: |");
        var seatGroups = allSpecs
            .GroupBy(s => s.Seat, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal);
        foreach (var grp in seatGroups)
        {
            int count = grp.Count();
            double share = totalClassified > 0 ? 100.0 * count / totalClassified : 0.0;
            long sumMs = grp.Sum(x => x.ElapsedMs);
            long sumTok = grp.Sum(x => (long)x.OutputTokens);
            double avgMs = count > 0 ? sumMs / (double)count : 0.0;
            double avgTok = count > 0 ? sumTok / (double)count : 0.0;
            double tokPerSec = sumMs > 0 ? sumTok / (sumMs / 1000.0) : 0.0;
            sb.AppendLine($"| `{grp.Key}` | {count:N0} | {share:F1}% | {avgMs:F0} | {avgTok:F1} | {sumTok:N0} | {tokPerSec:F1} |");
        }
        sb.AppendLine();

        // Section 2: Ranked Primitive ROI Table (All 12 Fixed Tags)
        sb.AppendLine("## 2. Ranked Primitive ROI Table (All 12 Fixed Geometry Tags)");
        sb.AppendLine();
        sb.AppendLine(
            $"*Projected unlocks are scaled linearly across the **{dbProjectionBase:N0}** measured-drawing structures currently indexed in `{dbPath}`" +
            (dbProjectionBase != FullLocMeasuredBaseline
                ? $" (and noted in parentheses for the full ~{FullLocMeasuredBaseline:N0} LoC measured corpus).*"
                : ".*"));
        sb.AppendLine();
        sb.AppendLine($"| Rank | Missing Primitive | Hits (of {totalClassified:N0}) | % of Unique Measured Corpus | Est. Measured Buildings Unlocked | Exemplar LoC Landmarks |");
        sb.AppendLine("| ---: | --- | ---: | ---: | ---: | --- |");

        for (int i = 0; i < aggregates.Count; i++)
        {
            var agg = aggregates[i];
            int projectedDb = totalClassified > 0
                ? (int)Math.Round((agg.HitCount / (double)totalClassified) * dbProjectionBase)
                : 0;
            int projectedFull = totalClassified > 0
                ? (int)Math.Round((agg.HitCount / (double)totalClassified) * FullLocMeasuredBaseline)
                : 0;
            string unlockedCell = dbProjectionBase != FullLocMeasuredBaseline
                ? $"**{projectedDb:N0}** (~{projectedFull:N0} full LoC)"
                : $"**{projectedDb:N0}**";

            string exemplars = agg.Exemplars.Count == 0
                ? "*(none in sample)*"
                : string.Join("; ", agg.Exemplars.Take(3).Select(e => $"`{e.ItemId}` {EscapeMd(Truncate(e.Title, 44))}"));

            sb.AppendLine($"| {i + 1} | `{agg.Tag}` | {agg.HitCount:N0} | {agg.PctOfClassified:F1}% | {unlockedCell} | {exemplars} |");
        }
        sb.AppendLine();

        // Section 3: Complexity & Archetype Breakdown
        sb.AppendLine("## 3. Complexity & Archetype Breakdown");
        sb.AppendLine();
        sb.AppendLine("### Complexity Tiers");
        sb.AppendLine();
        sb.AppendLine("| Complexity Tier | Count | Share | Avg Missing Primitives | Avg Envelope (W × D × Ridge m) |");
        sb.AppendLine("| --- | ---: | ---: | ---: | --- |");
        string[] tiers = ["Extravagant", "Compound", "Standard"];
        foreach (string tier in tiers)
        {
            var rows = allSpecs.Where(s => s.Complexity.Equals(tier, StringComparison.OrdinalIgnoreCase)).ToList();
            if (rows.Count == 0)
            {
                sb.AppendLine($"| {tier} | 0 | 0.0% | 0.00 | — |");
                continue;
            }
            double pct = totalClassified > 0 ? 100.0 * rows.Count / totalClassified : 0.0;
            double avgG = rows.Average(r => r.MissingPrimitives.Count);
            double avgW = rows.Average(r => r.WidthM);
            double avgD = rows.Average(r => r.DepthM);
            double avgRh = rows.Average(r => r.RidgeM);
            sb.AppendLine($"| **{tier}** | {rows.Count:N0} | {pct:F1}% | {avgG:F2} | {avgW:F1} × {avgD:F1} × {avgRh:F1} m |");
        }
        sb.AppendLine();

        sb.AppendLine("### Archetype Distribution");
        sb.AppendLine();
        sb.AppendLine("| Archetype | Count | Share | Primary Category | Avg Envelope (m) | Top Missing Primitive |");
        sb.AppendLine("| --- | ---: | ---: | --- | --- | --- |");
        var archGroups = allSpecs
            .GroupBy(s => s.Archetype, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var grp in archGroups)
        {
            var rows = grp.ToList();
            double pct = totalClassified > 0 ? 100.0 * rows.Count / totalClassified : 0.0;
            string topCat = rows.GroupBy(r => r.Category, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(c => c.Count()).First().Key;
            double avgW = rows.Average(r => r.WidthM);
            double avgD = rows.Average(r => r.DepthM);
            double avgRh = rows.Average(r => r.RidgeM);
            string topPrim = rows
                .SelectMany(r => r.MissingPrimitives)
                .GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(t => t.Count())
                .Select(t => $"`{t.Key}` ({t.Count()})")
                .FirstOrDefault() ?? "*(none)*";
            sb.AppendLine($"| `{grp.Key}` | {rows.Count:N0} | {pct:F1}% | {EscapeMd(topCat)} | {avgW:F1} × {avgD:F1} × {avgRh:F1} | {topPrim} |");
        }
        sb.AppendLine();

        // Section 4: Recommended Next 2-3 MechNet.Factory Primitive Tickets
        sb.AppendLine("## 4. Recommended Next MechNet.Factory Primitive Tickets (Auto-Ranked by ROI)");
        sb.AppendLine();
        var topTickets = aggregates.Where(a => a.HitCount > 0).Take(3).ToList();
        if (topTickets.Count == 0)
        {
            sb.AppendLine("No missing-geometry primitive hits recorded yet; classify additional measured structures to rank MechNet.Factory tickets.");
        }
        else
        {
            for (int i = 0; i < topTickets.Count; i++)
            {
                var agg = topTickets[i];
                var bp = TicketBlueprints.TryGetValue(agg.Tag, out var found)
                    ? found
                    : new TicketBlueprint($"src/ArchTwin.Core/{agg.Tag}.cs", agg.Tag, DiscoveryPrimitives.Descriptions.GetValueOrDefault(agg.Tag, ""));
                int projectedDb = totalClassified > 0
                    ? (int)Math.Round((agg.HitCount / (double)totalClassified) * dbProjectionBase)
                    : 0;
                int projectedFull = totalClassified > 0
                    ? (int)Math.Round((agg.HitCount / (double)totalClassified) * FullLocMeasuredBaseline)
                    : 0;
                string desc = DiscoveryPrimitives.Descriptions.GetValueOrDefault(agg.Tag, bp.ContractSummary);
                string benchmarks = string.Join(", ", agg.Exemplars.Take(4).Select(e => $"`{e.ItemId}` ({EscapeMd(Truncate(e.Title, 38))})"));

                sb.AppendLine($"### Ticket P{i + 1}: `{agg.Tag}` — {bp.Title}");
                sb.AppendLine($"- **Measured ROI:** **{agg.HitCount:N0} / {totalClassified:N0}** classified structures (**{agg.PctOfClassified:F1}%**) -> unlocks est. **{projectedDb:N0}** DB measured buildings (~**{projectedFull:N0}** across full LoC measured corpus).");
                sb.AppendLine($"- **Target Pure `ArchTwin.Core` Module (`<= 120` LoC):** `{bp.ModuleFile}`");
                sb.AppendLine($"- **Gap Definition:** {desc}");
                sb.AppendLine($"- **Emitter Contract:** {bp.ContractSummary}");
                sb.AppendLine($"- **Benchmark Validation Landmarks:** {benchmarks}");
                sb.AppendLine();
            }
        }

        string fullReportPath = Path.GetFullPath(reportPath);
        string? dir = Path.GetDirectoryName(fullReportPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(fullReportPath, sb.ToString(), Encoding.UTF8);
    }

    private static void MaybeLogProgress(
        int cumulativeDone,
        int cumulativeTotal,
        int doneThisRun,
        TimeSpan elapsed,
        List<LiveSeatState> seats,
        bool force)
    {
        if (!force && doneThisRun % ProgressInterval != 0) return;

        double sec = Math.Max(0.001, elapsed.TotalSeconds);
        double ips = doneThisRun / sec;
        double msPerItem = doneThisRun > 0 ? elapsed.TotalMilliseconds / doneThisRun : 0.0;
        Console.WriteLine(
            $"[discover-fleet] {cumulativeDone}/{cumulativeTotal} | {ips:F1} items/s | {msPerItem:F0} ms/item | seats: {FormatSeatCounts(seats)}");
    }

    private static string FormatSeatCounts(List<LiveSeatState> seats) =>
        string.Join(" ", seats.Select(s => $"{ShortSeatLabel(s.Name)}={Volatile.Read(ref s.Succeeded)}"));

    private static string ShortSeatLabel(string seatName) => seatName.ToLowerInvariant() switch
    {
        "i7-tool-5070" => "i7",
        "am4-tool-4070ti" => "4070ti",
        "omen-qwen4-35b" => "qwen4",
        "am4-vllm" => "am4",
        "omen-flash-next" => "flash",
        "omen-gpt-oss-120b" => "gpt120b",
        _ => seatName,
    };

    private static string FormatDuration(double seconds)
    {
        if (seconds < 60.0) return $"{seconds:F1} s";
        if (seconds < 3600.0) return $"{seconds / 60.0:F1} min";
        return $"{seconds / 3600.0:F2} hr ({seconds / 60.0:F0} min)";
    }

    private static string LoadDoorBearerToken()
    {
        string[] envVars = ["OPENAI_API_KEY", "ARCHTWIN_API_KEY"];
        foreach (string env in envVars)
        {
            string? val = Environment.GetEnvironmentVariable(env);
            if (!string.IsNullOrWhiteSpace(val)) return val.Trim();
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] paths =
        [
            Path.Combine(home, ".config", "hearth", "antigravity-gemini.key"),
            Path.Combine(home, ".config", "hearth", "handoff.key"),
        ];
        foreach (string p in paths)
        {
            if (File.Exists(p))
            {
                string key = File.ReadAllText(p).Trim();
                if (!string.IsNullOrEmpty(key)) return key;
            }
        }

        throw new FileNotFoundException(
            "No Door bearer token found in OPENAI_API_KEY, ARCHTWIN_API_KEY, or ~/.config/hearth/{antigravity-gemini.key,handoff.key}.");
    }

    private static int QueryScalarInt(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        object? val = cmd.ExecuteScalar();
        return val is null or DBNull ? 0 : Convert.ToInt32(val, CultureInfo.InvariantCulture);
    }

    private static List<string> ParseJsonStringArray(string json)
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
                    if (!string.IsNullOrEmpty(s)) list.Add(s);
                }
            }
        }
        catch
        {
            // Ignore malformed metadata JSON arrays.
        }
        return list;
    }

    private static double ReadRequiredDouble(JsonElement root, string prop)
    {
        if (!root.TryGetProperty(prop, out var el))
            throw new InvalidDataException($"Missing required numeric field '{prop}'.");
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out double d) && double.IsFinite(d)) return d;
        if (el.ValueKind == JsonValueKind.String &&
            double.TryParse(el.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double ds) &&
            double.IsFinite(ds))
        {
            return ds;
        }
        throw new InvalidDataException($"Invalid numeric field '{prop}'.");
    }

    private static double ReadDouble(JsonElement root, string prop, double fallback)
    {
        if (!root.TryGetProperty(prop, out var el)) return fallback;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out double d) && double.IsFinite(d)) return d;
        if (el.ValueKind == JsonValueKind.String &&
            double.TryParse(el.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double ds) &&
            double.IsFinite(ds))
        {
            return ds;
        }
        return fallback;
    }

    private static int ReadInt(JsonElement root, string prop, int fallback)
    {
        if (!root.TryGetProperty(prop, out var el)) return fallback;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int i)) return i;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out double d)) return (int)Math.Round(d);
        if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int si)) return si;
        return fallback;
    }

    private static bool ReadBool(JsonElement root, string prop, bool fallback)
    {
        if (!root.TryGetProperty(prop, out var el)) return fallback;
        if (el.ValueKind == JsonValueKind.True) return true;
        if (el.ValueKind == JsonValueKind.False) return false;
        if (el.ValueKind == JsonValueKind.String && bool.TryParse(el.GetString(), out bool b)) return b;
        return fallback;
    }

    private static string ReadRequiredString(JsonElement root, string prop)
    {
        string s = ReadString(root, prop, "");
        if (string.IsNullOrWhiteSpace(s))
            throw new InvalidDataException($"Missing required string field '{prop}'.");
        return s;
    }

    private static string ReadString(JsonElement root, string prop, string fallback) =>
        root.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String
            ? (el.GetString() ?? fallback).Trim()
            : fallback;

    private static string Truncate(string s, int maxLen) =>
        s.Length <= maxLen ? s : s[..Math.Max(0, maxLen - 3)].TrimEnd() + "...";

    private static string EscapeMd(string s) =>
        s.Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim();
}
