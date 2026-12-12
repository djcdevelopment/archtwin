using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ArchTwin.Core;

namespace ArchTwin.Cli;

public sealed record ClassifiedBuildingRecord(
    string Id,
    string SurveyId,
    string Title,
    string ShortTitle,
    string Subtitle,
    string SourceUrl,
    string Location,
    string StateRegion,
    string YearBuilt,
    string Description,
    string BuildingCategory,
    string ComplexityTier,
    string Archetype,
    double WidthM,
    double DepthM,
    double EaveHeightM,
    double RidgeHeightM,
    string RoofForm,
    string LowerWallMaterial,
    string UpperWallMaterial,
    string RoofMaterial,
    bool HasPorch,
    bool HasPortico,
    int DormerCount,
    string? ChimneySide,
    bool HasWing,
    string WingSide,
    bool HasTower,
    double TowerRadiusM,
    double TowerHeightM,
    int TowerSides,
    string TowerPosition,
    bool HasDome,
    double DomeRadiusM,
    double DomeHeightM,
    string DomeMaterial,
    bool HasCupola,
    bool HasSpire,
    double SpireHeightM,
    bool HasWrapPorch,
    bool IsMansardRoof,
    int BayWindowCount,
    IReadOnlyList<string> KnownGeometryLimits,
    string ClassifierSeat,
    long ElapsedMs,
    bool RetryUsed);

public sealed record ClassifiedLocPack(
    string Schema,
    string ClassifiedAtUtc,
    int TotalCount,
    long TotalWallClockMs,
    double CloudCostUsd,
    Dictionary<string, int> SeatCounts,
    IReadOnlyList<ClassifiedBuildingRecord> Buildings);

public sealed record DiscoveredFleetSeat(
    string Name,
    string Host,
    int EffectiveSlots);

public sealed record FleetCapacitySnapshot(
    IReadOnlyList<DiscoveredFleetSeat> OnlineSeats,
    int TotalEffectiveSlots,
    bool DiscoveredFromDoor,
    string? DiscoveryWarning);

public static class FleetArchClassifier
{
    private const string DefaultDoorBaseUrl = "http://127.0.0.1:8710";
    private const string UnpinnedModel = "auto";
    private const string BulkWorkloadClass = "bulk_evolution";
    private const int ConservativeFallbackConcurrency = 4;
    private const int MaxClassificationAttempts = 3;

    private readonly record struct DoorChatReply(string Content, string ExecutedSeat);

    private const string SystemPrompt = """
        You are a historic architectural preservation engineer classifying real Library of Congress HABS/HAER/HALS records for a parametric 3D CAD massing compiler.
        Return ONLY ONE valid JSON object (no markdown fences, no commentary, no extra keys) with these exact camelCase fields:
        {
          "shortTitle": "Concise Landmark Name (<= 48 chars)",
          "widthM": "<number: historically authentic footprint width in meters>",
          "depthM": "<number: historically authentic footprint depth in meters>",
          "eaveHeightM": "<number: main wall eave height in meters>",
          "ridgeHeightM": "<number: main roof ridge height in meters, strictly > eaveHeightM + 1.4>",
          "roofForm": "gable|gambrel|hip|mansard",
          "lowerWallMaterial": "timber|log|stone|brick|concrete|shingle|slate|metal|painted_clapboard|barn_red|limestone|copper_patina|terracotta|wrought_iron",
          "upperWallMaterial": "same material enum",
          "roofMaterial": "shingle|slate|metal|copper_patina|terracotta|timber",
          "archetype": "lighthouse|octagon_house|round_barn|courthouse|mansard_mansion|victorian_turret|church|covered_bridge|fort_mill|grand_estate|standard",
          "hasTower": true_or_false,
          "towerRadiusM": "<number: radius in meters>",
          "towerHeightM": "<number: tower shaft height in meters>",
          "towerSides": "<integer 4..24>",
          "towerPosition": "center|front_center|corner_se|corner_sw|corner_ne|corner_nw",
          "hasDome": true_or_false,
          "domeRadiusM": "<number: dome radius in meters>",
          "domeHeightM": "<number: dome height in meters>",
          "domeMaterial": "copper_patina|metal|slate|limestone|terracotta",
          "hasCupola": true_or_false,
          "hasSpire": true_or_false,
          "spireHeightM": "<number: spire height in meters>",
          "hasWrapPorch": true_or_false,
          "isMansardRoof": true_or_false,
          "bayWindowCount": "<integer 0..4>",
          "hasPorch": true_or_false,
          "hasPortico": true_or_false,
          "dormerCount": "<integer 0..5>",
          "hasWing": true_or_false,
          "wingSide": "east|west|north",
          "chimneySide": "west|east|none",
          "buildingCategory": "Lighthouses & Towers|Octagon & Round Houses|Round & Polygonal Barns|Civic & Monumental Domes|Mansard Mansions|Victorian Turret Estates|Churches & Steeples|Bridges & Engineering|Forts & Stone Mills|Depots & Grand Estates",
          "stateRegion": "Full US State Name",
          "yearBuilt": "4-digit year or empty string",
          "complexityTier": "Landmark|Monumental|Extravagant|Vernacular",
          "knownGeometryLimits": [
            "1 to 3 honest concise engineering notes stating specific architectural elements of THIS real building that box/frustum/cylinder/dome massing simplifies or omits"
          ]
        }
        NUMERIC VALUES MUST BE REAL JSON NUMBERS (not quoted strings) tailored specifically to THIS historic landmark!
        HISTORIC PROPORTION GUIDELINES (vary realistically per building!):
        - Lighthouses: widthM=7..12, depthM=6..10, eaveHeightM=3.2..5.5, ridgeHeightM=5.2..7.8, archetype="lighthouse", hasTower=true, towerPosition="center", towerSides=16, towerRadiusM=2.2..3.5, towerHeightM=14..28, hasDome=true, domeMaterial="copper_patina" or "wrought_iron".
        - Octagon houses: widthM=10..15, depthM=10..15, eaveHeightM=5.8..8.2, ridgeHeightM=8.0..10.8, archetype="octagon_house", hasTower=true, towerPosition="center", towerSides=8, towerRadiusM=4.2..6.5, towerHeightM=6.2..9.0, hasCupola=true.
        - Round/polygonal barns: widthM=14..22, depthM=14..22, eaveHeightM=5.0..7.5, ridgeHeightM=9.5..14.0, archetype="round_barn", hasTower=true, towerPosition="center", towerSides=12 or 16, towerRadiusM=5.5..9.0, towerHeightM=6.0..9.5, hasCupola=true, lowerWallMaterial="barn_red" or "timber".
        - Courthouses/Capitols: widthM=20..38, depthM=15..26, eaveHeightM=8.5..14.0, ridgeHeightM=12.0..18.5, archetype="courthouse", hasDome=true, domeRadiusM=3.5..6.0, domeHeightM=3.8..6.8, hasCupola=true, hasPortico=true, lowerWallMaterial="limestone" or "brick".
        - Second Empire Mansard: widthM=13..22, depthM=10..16, eaveHeightM=6.5..9.5, ridgeHeightM=9.5..13.5, archetype="mansard_mansion", isMansardRoof=true, roofForm="mansard", dormerCount=2..4, bayWindowCount=1..3, optional corner tower.
        - Queen Anne / Victorian Turret: widthM=12..19, depthM=10..15, eaveHeightM=5.8..8.5, ridgeHeightM=8.8..12.5, archetype="victorian_turret", hasTower=true, towerPosition="corner_se" or "corner_sw", towerSides=8, towerRadiusM=1.8..2.6, towerHeightM=8.5..12.0, hasSpire=true, hasWrapPorch=true, bayWindowCount=1..3.
        - Churches & Steeples: widthM=12..20, depthM=18..30, eaveHeightM=6.2..10.5, ridgeHeightM=10.5..16.0, archetype="church", hasTower=true, towerPosition="front_center", towerSides=4, towerRadiusM=2.0..3.0, towerHeightM=11..18, hasSpire=true, spireHeightM=8..14.
        - Covered Bridges: widthM=22..42, depthM=5.5..7.5, eaveHeightM=3.8..4.8, ridgeHeightM=6.2..7.5, archetype="covered_bridge", lowerWallMaterial="barn_red" or "timber".
        - Forts & Stone Mills: widthM=14..32, depthM=10..22, eaveHeightM=5.5..11.0, ridgeHeightM=8.5..14.5, archetype="fort_mill", lowerWallMaterial="stone" or "brick", optional tower/cupola.
        - Railroad Depots & Grand Estates: widthM=18..34, depthM=10..18, eaveHeightM=5.0..9.5, ridgeHeightM=8.5..13.5, archetype="grand_estate", hasPortico or hasWrapPorch, optional cupola/tower/wing.
        - Always include 1-3 SPECIFIC, HONEST strings in knownGeometryLimits!
        """;

    public static async Task<ClassifiedLocPack> ClassifyAllAsync(
        string harvestedPackPath,
        string outputPath,
        int maxConcurrency = 16,
        CancellationToken ct = default)
    {
        if (!File.Exists(harvestedPackPath))
            throw new FileNotFoundException($"Harvested LoC pack not found: {harvestedPackPath}");

        var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var pack = JsonSerializer.Deserialize<HarvestedLocPack>(File.ReadAllText(harvestedPackPath), jsonOpts)
            ?? throw new InvalidDataException($"Failed to parse {harvestedPackPath}");

        string doorBaseUrl = ResolveDoorBaseUrl();
        string chatUrl = $"{doorBaseUrl}/v1/chat/completions";
        string token = LoadDoorBearerToken();

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(75) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        http.DefaultRequestHeaders.Add("X-Hearth-Workload-Class", BulkWorkloadClass);

        FleetCapacitySnapshot fleet = await DiscoverLiveFleetAsync(http, doorBaseUrl, ct);
        int effectiveConcurrency = ComputeEffectiveConcurrency(maxConcurrency, fleet);

        var totalSw = Stopwatch.StartNew();
        using var sem = new SemaphoreSlim(effectiveConcurrency);
        var results = new ClassifiedBuildingRecord[pack.Records.Count];
        var seatCounts = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        int completed = 0;

        if (fleet.DiscoveredFromDoor)
        {
            string seatSummary = string.Join(", ", fleet.OnlineSeats.Select(s => $"{s.Name}:{s.EffectiveSlots}"));
            Console.WriteLine(
                $"[Fleet] Dispatching {pack.Records.Count} LoC buildings concurrently (concurrency={effectiveConcurrency}, unpinned model={UnpinnedModel}, workload={BulkWorkloadClass}) across {fleet.OnlineSeats.Count} live Door seats ({fleet.TotalEffectiveSlots} slots): {seatSummary}");
        }
        else
        {
            Console.WriteLine(
                $"[Fleet] Door fleet-state unavailable ({fleet.DiscoveryWarning ?? "unknown"}); failing open to unpinned model={UnpinnedModel} (concurrency={effectiveConcurrency}, workload={BulkWorkloadClass})...");
        }

        var tasks = new Task[pack.Records.Count];
        for (int i = 0; i < pack.Records.Count; i++)
        {
            int idx = i;
            var rec = pack.Records[idx];
            tasks[idx] = Task.Run(async () =>
            {
                await sem.WaitAsync(ct);
                try
                {
                    var classified = await ClassifyOneWithRetryAsync(http, chatUrl, rec, ct);
                    results[idx] = classified;
                    seatCounts.AddOrUpdate(classified.ClassifierSeat, 1, (_, c) => c + 1);
                    int done = Interlocked.Increment(ref completed);
                    Console.WriteLine($"  [{done,2}/{pack.Records.Count}] {rec.Id,-8} seat={classified.ClassifierSeat,-16} {classified.ElapsedMs,5}ms | {classified.Archetype,-16} {classified.WidthM:F1}x{classified.DepthM:F1}x{classified.RidgeHeightM:F1}m | limits={classified.KnownGeometryLimits.Count}");
                }
                finally
                {
                    sem.Release();
                }
            }, ct);
        }

        await Task.WhenAll(tasks);
        totalSw.Stop();

        string utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var outPack = new ClassifiedLocPack(
            Schema: "ArchTwinLocClassified.v1",
            ClassifiedAtUtc: utc,
            TotalCount: results.Length,
            TotalWallClockMs: totalSw.ElapsedMilliseconds,
            CloudCostUsd: 0.0,
            SeatCounts: seatCounts.OrderBy(kv => kv.Key).ToDictionary(kv => kv.Key, kv => kv.Value),
            Buildings: results);

        string? dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var writeOpts = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
        };
        File.WriteAllText(outputPath, JsonSerializer.Serialize(outPack, writeOpts), Encoding.UTF8);

        string breakdown = string.Join(", ", outPack.SeatCounts.Select(kv => $"{kv.Key}={kv.Value}"));
        Console.WriteLine($"[Fleet] Classified {results.Length} buildings in {totalSw.ElapsedMilliseconds / 1000.0:F2}s ($0.00 cloud cost) | seats: {breakdown}");
        return outPack;
    }

    public static async Task<FleetCapacitySnapshot> DiscoverLiveFleetAsync(
        HttpClient http,
        string doorBaseUrl,
        CancellationToken ct = default)
    {
        string url = $"{doorBaseUrl.TrimEnd('/')}/v1/platform/fleet-state";
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var resp = await http.SendAsync(req, timeoutCts.Token);
            if (!resp.IsSuccessStatusCode)
                return new FleetCapacitySnapshot([], 0, false, $"HTTP {(int)resp.StatusCode} from {url}");

            string body = await resp.Content.ReadAsStringAsync(timeoutCts.Token);
            return ParseFleetStateJson(body);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new FleetCapacitySnapshot([], 0, false, ex.Message);
        }
    }

    public static FleetCapacitySnapshot ParseFleetStateJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("seats", out var seatsEl) || seatsEl.ValueKind != JsonValueKind.Array)
            return new FleetCapacitySnapshot([], 0, false, "Missing seats array in FleetStateTensor.v1");

        var seats = new List<DiscoveredFleetSeat>();
        foreach (var seatEl in seatsEl.EnumerateArray())
        {
            if (seatEl.ValueKind != JsonValueKind.Object) continue;
            if (!ReadBool(seatEl, "online", false)) continue;

            string name = ReadString(seatEl, "name", "");
            string host = ReadString(seatEl, "host", "");
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (host.Equals("fx99", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("fx99-", StringComparison.OrdinalIgnoreCase))
                continue;
            if (name.Contains("perception", StringComparison.OrdinalIgnoreCase)
                || name.Contains("ocr", StringComparison.OrdinalIgnoreCase))
                continue;

            bool hasKv = seatEl.TryGetProperty("kvPoolTokens", out _);
            bool hasDec = seatEl.TryGetProperty("rDecTokS", out _);
            if ((hasKv || hasDec) && ReadDouble(seatEl, "kvPoolTokens", 0) <= 0 && ReadDouble(seatEl, "rDecTokS", 0) <= 0)
                continue;

            int slots = ReadInt(seatEl, "effective_parallel_slots", 0);
            if (slots <= 0) slots = ReadInt(seatEl, "parallelSlots", 0);
            if (slots <= 0) continue;

            seats.Add(new DiscoveredFleetSeat(name, host, slots));
        }

        seats.Sort((a, b) => StringComparer.Ordinal.Compare(a.Name, b.Name));
        int totalSlots = seats.Sum(s => s.EffectiveSlots);
        return seats.Count > 0
            ? new FleetCapacitySnapshot(seats, totalSlots, true, null)
            : new FleetCapacitySnapshot([], 0, false, "Door fleet-state reported 0 online LLM seats");
    }

    public static int ComputeEffectiveConcurrency(int requestedMaxConcurrency, FleetCapacitySnapshot fleet)
    {
        if (fleet.DiscoveredFromDoor && fleet.TotalEffectiveSlots > 0)
            return requestedMaxConcurrency > 0
                ? Math.Clamp(requestedMaxConcurrency, 1, fleet.TotalEffectiveSlots)
                : fleet.TotalEffectiveSlots;

        return requestedMaxConcurrency > 0
            ? Math.Clamp(requestedMaxConcurrency, 1, ConservativeFallbackConcurrency)
            : ConservativeFallbackConcurrency;
    }

    private static string ResolveDoorBaseUrl()
    {
        string? env = Environment.GetEnvironmentVariable("HEARTH_DOOR_URL");
        return string.IsNullOrWhiteSpace(env) ? DefaultDoorBaseUrl : env.Trim().TrimEnd('/');
    }

    private static async Task<ClassifiedBuildingRecord> ClassifyOneWithRetryAsync(
        HttpClient http,
        string chatUrl,
        HarvestedLocRecord rec,
        CancellationToken ct)
    {
        var errors = new List<string>();
        string userPrompt = BuildUserPrompt(rec);

        for (int attempt = 0; attempt < MaxClassificationAttempts; attempt++)
        {
            try
            {
                var sw = Stopwatch.StartNew();
                DoorChatReply reply = await CallDoorAsync(http, chatUrl, userPrompt, ct);
                sw.Stop();
                return ParseAndValidate(rec, reply.Content, reply.ExecutedSeat, sw.ElapsedMilliseconds, retryUsed: attempt > 0);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                errors.Add($"attempt{attempt + 1}:{ex.Message}");
                if (attempt + 1 < MaxClassificationAttempts)
                {
                    Console.WriteLine($"  [WARN] {rec.Id} attempt {attempt + 1}/{MaxClassificationAttempts} failed ({ex.Message}); retrying unpinned via Door (model={UnpinnedModel})...");
                    await Task.Delay(TimeSpan.FromMilliseconds(250 * (attempt + 1)), ct);
                }
            }
        }

        throw new InvalidOperationException(
            $"Fail-loud classification failure for '{rec.Id}': {string.Join(" ; ", errors)}");
    }

    private static string BuildUserPrompt(HarvestedLocRecord rec)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"LoC ID: {rec.Id}");
        sb.AppendLine($"Survey ID: {rec.SurveyId}");
        sb.AppendLine($"Title: {rec.Title}");
        sb.AppendLine($"Location: {rec.Location} (State: {rec.StateRegion})");
        if (!string.IsNullOrWhiteSpace(rec.YearBuilt)) sb.AppendLine($"Year Built Hint: {rec.YearBuilt}");
        sb.AppendLine($"Query Category Hint: {rec.CategoryHint} (Archetype Hint: {rec.ArchetypeHint})");
        if (rec.Subjects.Count > 0) sb.AppendLine($"Subjects: {string.Join(", ", rec.Subjects.Take(12))}");
        if (!string.IsNullOrWhiteSpace(rec.Description)) sb.AppendLine($"Description: {rec.Description}");
        if (rec.Notes.Count > 0)
        {
            string notesJoined = string.Join(" | ", rec.Notes.Take(5));
            if (notesJoined.Length > 700) notesJoined = notesJoined[..700];
            sb.AppendLine($"Notes: {notesJoined}");
        }
        sb.AppendLine("Emit ONLY the strict JSON object.");
        return sb.ToString();
    }

    private static async Task<DoorChatReply> CallDoorAsync(
        HttpClient http,
        string chatUrl,
        string userPrompt,
        CancellationToken ct)
    {
        var payload = new
        {
            model = UnpinnedModel,
            messages = new object[]
            {
                new { role = "system", content = SystemPrompt },
                new { role = "user", content = userPrompt },
            },
            max_tokens = 1800,
            temperature = 0.15,
            chat_template_kwargs = new { enable_thinking = false },
        };
        string body = JsonSerializer.Serialize(payload);
        using var req = new HttpRequestMessage(HttpMethod.Post, chatUrl)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        using var resp = await http.SendAsync(req, ct);
        string respText = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"Door HTTP {(int)resp.StatusCode}: {(respText.Length > 200 ? respText[..200] : respText)}");

        using var doc = JsonDocument.Parse(respText);
        string? content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();
        if (string.IsNullOrWhiteSpace(content))
            throw new InvalidDataException("Empty message.content from Door");

        string executedSeat = ExtractExecutedSeat(resp, doc.RootElement);
        return new DoorChatReply(content, executedSeat);
    }

    private static string ExtractExecutedSeat(HttpResponseMessage resp, JsonElement root)
    {
        if (resp.Headers.TryGetValues("X-Hearth-Seat", out var seatVals))
        {
            string? seat = seatVals.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
            if (!string.IsNullOrEmpty(seat)) return seat;
        }
        if (resp.Headers.TryGetValues("X-Hearth-Model", out var modelVals))
        {
            string? headerModel = modelVals.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
            if (!string.IsNullOrEmpty(headerModel)) return headerModel;
        }
        string bodyModel = ReadString(root, "model", "");
        return string.IsNullOrWhiteSpace(bodyModel) ? UnpinnedModel : bodyModel;
    }

    private static ClassifiedBuildingRecord ParseAndValidate(
        HarvestedLocRecord rec,
        string rawContent,
        string seat,
        long elapsedMs,
        bool retryUsed)
    {
        string jsonText = ExtractJsonObject(rawContent);
        using var doc = JsonDocument.Parse(jsonText);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Classifier output root is not a JSON object.");

        double rawW = ReadRequiredDouble(root, "widthM");
        double rawD = ReadRequiredDouble(root, "depthM");
        double rawEave = ReadRequiredDouble(root, "eaveHeightM");
        double rawRidge = ReadRequiredDouble(root, "ridgeHeightM");

        double w = Math.Round(Math.Clamp(rawW, 5.0, 45.0), 2);
        double d = Math.Round(Math.Clamp(rawD, 5.0, 35.0), 2);
        double eave = Math.Round(Math.Clamp(rawEave, 2.5, 18.0), 2);
        double ridge = Math.Round(Math.Clamp(rawRidge, eave + 1.2, Math.Max(eave + 10.0, 26.0)), 2);

        string roofForm = NormalizeRoofForm(ReadString(root, "roofForm", "gable"));
        string lowerMat = NormalizeMaterial(ReadRequiredString(root, "lowerWallMaterial"), MaterialClass.Stone);
        string upperMat = NormalizeMaterial(ReadString(root, "upperWallMaterial", lowerMat), lowerMat);
        string roofMat = NormalizeMaterial(ReadRequiredString(root, "roofMaterial"), MaterialClass.Slate);

        string archetype = NormalizeArchetype(ReadString(root, "archetype", rec.ArchetypeHint), rec.ArchetypeHint);
        bool hasTower = ReadBool(root, "hasTower", archetype is "lighthouse" or "octagon_house" or "round_barn" or "victorian_turret" or "church");
        double towerR = Math.Round(Math.Clamp(ReadDouble(root, "towerRadiusM", 2.2), 1.0, Math.Max(1.4, Math.Min(w, d) * 0.45)), 2);
        double towerH = Math.Round(Math.Clamp(ReadDouble(root, "towerHeightM", 12.0), 4.5, 34.0), 2);
        int towerSides = Math.Clamp(ReadInt(root, "towerSides", archetype == "church" ? 4 : archetype == "lighthouse" ? 16 : 8), 4, 24);
        string towerPos = NormalizeTowerPosition(ReadString(root, "towerPosition", "front_center"));

        bool hasDome = ReadBool(root, "hasDome", archetype is "lighthouse" or "courthouse");
        double domeR = Math.Round(Math.Clamp(ReadDouble(root, "domeRadiusM", 3.2), 1.4, Math.Max(1.6, Math.Min(w, d) * 0.42)), 2);
        double domeH = Math.Round(Math.Clamp(ReadDouble(root, "domeHeightM", 3.4), 1.6, 8.5), 2);
        string domeMat = NormalizeMaterial(ReadString(root, "domeMaterial", MaterialClass.CopperPatina), MaterialClass.CopperPatina);

        bool hasCupola = ReadBool(root, "hasCupola", archetype is "courthouse" or "octagon_house" or "round_barn");
        bool hasSpire = ReadBool(root, "hasSpire", archetype is "church" or "victorian_turret");
        double spireH = Math.Round(Math.Clamp(ReadDouble(root, "spireHeightM", 6.5), 2.8, 16.0), 2);
        bool hasWrapPorch = ReadBool(root, "hasWrapPorch", archetype == "victorian_turret");
        bool isMansard = ReadBool(root, "isMansardRoof", roofForm == "mansard" || archetype == "mansard_mansion");
        int bayWindows = Math.Clamp(ReadInt(root, "bayWindowCount", 0), 0, 4);

        bool hasPorch = ReadBool(root, "hasPorch", false);
        bool hasPortico = ReadBool(root, "hasPortico", archetype is "courthouse" or "grand_estate");
        int dormers = Math.Clamp(ReadInt(root, "dormerCount", 0), 0, 5);
        bool hasWing = ReadBool(root, "hasWing", false);
        string wingSide = ReadString(root, "wingSide", "east").Trim().ToLowerInvariant();
        if (wingSide is not ("east" or "west" or "north")) wingSide = "east";

        string rawChim = ReadString(root, "chimneySide", "none").Trim().ToLowerInvariant();
        string? chimneySide = rawChim is "east" or "west" ? rawChim : null;

        string category = ReadString(root, "buildingCategory", rec.CategoryHint);
        if (string.IsNullOrWhiteSpace(category)) category = rec.CategoryHint;
        string stateRegion = ReadString(root, "stateRegion", rec.StateRegion);
        if (string.IsNullOrWhiteSpace(stateRegion) || stateRegion.Equals("USA", StringComparison.OrdinalIgnoreCase))
            stateRegion = rec.StateRegion;
        string yearBuilt = ReadString(root, "yearBuilt", rec.YearBuilt);
        if (string.IsNullOrWhiteSpace(yearBuilt)) yearBuilt = rec.YearBuilt;
        string complexity = ReadString(root, "complexityTier", "Extravagant");
        if (string.IsNullOrWhiteSpace(complexity)) complexity = "Extravagant";

        var limits = ReadStringList(root, "knownGeometryLimits")
            .Where(s => s.Length >= 8)
            .Take(3)
            .ToList();
        if (limits.Count == 0)
            throw new InvalidDataException("Missing required non-empty knownGeometryLimits array.");

        string shortTitle = ReadString(root, "shortTitle", "");
        if (string.IsNullOrWhiteSpace(shortTitle))
            shortTitle = MakeShortTitle(rec.Title);
        if (shortTitle.Length > 56) shortTitle = shortTitle[..53].TrimEnd() + "...";

        string subtitle = string.IsNullOrWhiteSpace(yearBuilt)
            ? $"{category} · {stateRegion}"
            : $"{category} · {stateRegion} ({yearBuilt})";

        return new ClassifiedBuildingRecord(
            Id: rec.Id,
            SurveyId: rec.SurveyId,
            Title: rec.Title,
            ShortTitle: shortTitle,
            Subtitle: subtitle,
            SourceUrl: rec.SourceUrl,
            Location: rec.Location,
            StateRegion: stateRegion,
            YearBuilt: yearBuilt,
            Description: rec.Description,
            BuildingCategory: category,
            ComplexityTier: complexity,
            Archetype: archetype,
            WidthM: w,
            DepthM: d,
            EaveHeightM: eave,
            RidgeHeightM: ridge,
            RoofForm: roofForm,
            LowerWallMaterial: lowerMat,
            UpperWallMaterial: upperMat,
            RoofMaterial: roofMat,
            HasPorch: hasPorch,
            HasPortico: hasPortico,
            DormerCount: dormers,
            ChimneySide: chimneySide,
            HasWing: hasWing,
            WingSide: wingSide,
            HasTower: hasTower,
            TowerRadiusM: towerR,
            TowerHeightM: towerH,
            TowerSides: towerSides,
            TowerPosition: towerPos,
            HasDome: hasDome,
            DomeRadiusM: domeR,
            DomeHeightM: domeH,
            DomeMaterial: domeMat,
            HasCupola: hasCupola,
            HasSpire: hasSpire,
            SpireHeightM: spireH,
            HasWrapPorch: hasWrapPorch,
            IsMansardRoof: isMansard,
            BayWindowCount: bayWindows,
            KnownGeometryLimits: limits,
            ClassifierSeat: seat,
            ElapsedMs: elapsedMs,
            RetryUsed: retryUsed);
    }

    private static string ExtractJsonObject(string raw)
    {
        string text = raw.Trim();
        // Strip <think>...</think> if a model emitted reasoning tags
        int thinkEnd = text.LastIndexOf("</think>", StringComparison.OrdinalIgnoreCase);
        if (thinkEnd >= 0) text = text[(thinkEnd + "</think>".Length)..].Trim();

        int first = text.IndexOf('{');
        int last = text.LastIndexOf('}');
        if (first < 0 || last <= first)
            throw new InvalidDataException($"No JSON object found in response: {(text.Length > 120 ? text[..120] : text)}");
        return text[first..(last + 1)];
    }

    private static string NormalizeMaterial(string raw, string fallback)
    {
        string key = raw.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        if (MaterialPalette.All.ContainsKey(key)) return key;
        if (key.Contains("clapboard") || key.Contains("painted") || key.Contains("siding")) return MaterialClass.PaintedClapboard;
        if (key.Contains("barn") || key.Contains("red")) return MaterialClass.BarnRed;
        if (key.Contains("limestone") || key.Contains("marble") || key.Contains("granite")) return MaterialClass.Limestone;
        if (key.Contains("copper") || key.Contains("patina") || key.Contains("verdigris")) return MaterialClass.CopperPatina;
        if (key.Contains("terra") || key.Contains("tile") || key.Contains("clay")) return MaterialClass.Terracotta;
        if (key.Contains("iron") || key.Contains("steel")) return MaterialClass.WroughtIron;
        if (key.Contains("plaster") || key.Contains("stucco")) return MaterialClass.WarmPlaster;
        if (key.Contains("brick") || key.Contains("masonry")) return MaterialClass.Brick;
        if (key.Contains("stone") || key.Contains("sandstone") || key.Contains("cobble")) return MaterialClass.Stone;
        if (key.Contains("concrete") || key.Contains("cement")) return MaterialClass.Concrete;
        if (key.Contains("slate")) return MaterialClass.Slate;
        if (key.Contains("shingle") || key.Contains("shake")) return MaterialClass.Shingle;
        if (key.Contains("metal") || key.Contains("tin") || key.Contains("zinc")) return MaterialClass.Metal;
        if (key.Contains("log")) return MaterialClass.Log;
        if (key.Contains("wood") || key.Contains("timber") || key.Contains("frame")) return MaterialClass.Timber;
        return fallback;
    }

    private static string NormalizeRoofForm(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "gambrel" => "gambrel",
        "hip" or "hipped" => "hip",
        "mansard" => "mansard",
        _ => "gable",
    };

    private static string NormalizeArchetype(string raw, string hint)
    {
        string a = raw.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        return a switch
        {
            "lighthouse" or "octagon_house" or "round_barn" or "courthouse" or "mansard_mansion"
                or "victorian_turret" or "church" or "covered_bridge" or "fort_mill" or "grand_estate" or "standard" => a,
            _ => hint,
        };
    }

    private static string NormalizeTowerPosition(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "center" or "front_center" or "corner_se" or "corner_sw" or "corner_ne" or "corner_nw" => raw.Trim().ToLowerInvariant(),
        _ => "front_center",
    };

    private static string MakeShortTitle(string fullTitle)
    {
        string first = fullTitle.Split(',')[0].Trim();
        return first.Length > 52 ? first[..49].TrimEnd() + "..." : first;
    }

    private static double ReadRequiredDouble(JsonElement root, string prop)
    {
        if (!root.TryGetProperty(prop, out var el))
            throw new InvalidDataException($"Missing required numeric field '{prop}'.");
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out double d) && double.IsFinite(d)) return d;
        if (el.ValueKind == JsonValueKind.String && double.TryParse(el.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double ds)) return ds;
        throw new InvalidDataException($"Invalid numeric field '{prop}'.");
    }

    private static double ReadDouble(JsonElement root, string prop, double fallback)
    {
        if (!root.TryGetProperty(prop, out var el)) return fallback;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out double d) && double.IsFinite(d)) return d;
        if (el.ValueKind == JsonValueKind.String && double.TryParse(el.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double ds)) return ds;
        return fallback;
    }

    private static int ReadInt(JsonElement root, string prop, int fallback)
    {
        if (!root.TryGetProperty(prop, out var el)) return fallback;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int i)) return i;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out double d)) return (int)Math.Round(d);
        if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out int si)) return si;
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

    private static List<string> ReadStringList(JsonElement root, string prop)
    {
        var list = new List<string>();
        if (!root.TryGetProperty(prop, out var el) || el.ValueKind != JsonValueKind.Array) return list;
        foreach (var item in el.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                string s = (item.GetString() ?? "").Trim();
                if (!string.IsNullOrEmpty(s)) list.Add(s);
            }
        }
        return list;
    }

    private static string LoadDoorBearerToken()
    {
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
        throw new FileNotFoundException("No Door bearer token found under ~/.config/hearth/.");
    }
}
