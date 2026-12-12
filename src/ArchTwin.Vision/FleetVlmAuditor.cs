using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ArchTwin.Core;

namespace ArchTwin.Vision;

/// <summary>
/// Queries live HEARTH Door (:8710) vision/LLM posture and runs structured material auditing.
/// - Auto-uses a live vision-tagged VLM seat (e.g. omen-dense-27b in seat0-27b-vision) when online.
/// - Otherwise operates in honest Planned Degraded Mode (SG8): synthesizes real CLIP ViT-L-14 scores,
///   real wall/roof HSV color telemetry, Wikimedia descriptions, and LoC metadata on unpinned local pure-vLLM seats
///   (X-Hearth-Workload-Class: bulk_evolution, enable_thinking: false, fail-loud JSON validation).
/// </summary>
public sealed class FleetVlmAuditor : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _doorBaseUrl;
    private readonly string _bearerToken;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly HashSet<string> ValidWallMaterials = new(StringComparer.OrdinalIgnoreCase)
    {
        MaterialClass.PaintedClapboard,
        MaterialClass.WarmPlaster,
        MaterialClass.Brick,
        MaterialClass.Limestone,
        MaterialClass.Stone,
        MaterialClass.Concrete,
        MaterialClass.Timber,
        MaterialClass.Log,
        MaterialClass.BarnRed,
        MaterialClass.Shingle,
        MaterialClass.Metal,
    };

    private static readonly HashSet<string> ValidRoofMaterials = new(StringComparer.OrdinalIgnoreCase)
    {
        MaterialClass.CopperPatina,
        MaterialClass.Terracotta,
        MaterialClass.Slate,
        MaterialClass.Shingle,
        MaterialClass.Metal,
        MaterialClass.WroughtIron,
        MaterialClass.Timber,
    };

    public FleetVlmAuditor(string doorBaseUrl = "http://127.0.0.1:8710")
    {
        _doorBaseUrl = doorBaseUrl.TrimEnd('/');
        string keyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "hearth", "handoff.key");
        _bearerToken = File.Exists(keyPath) ? File.ReadAllText(keyPath).Trim() : "";

        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        if (!string.IsNullOrEmpty(_bearerToken))
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _bearerToken);
    }

    public async Task<FleetVisionPosture> ProbeFleetPostureAsync(OmenPerceptionClient perception, CancellationToken ct = default)
    {
        string activeConfig = "unknown";

        using (var cfgResp = await _http.GetAsync($"{_doorBaseUrl}/v1/platform/resolved-config", ct))
        {
            cfgResp.EnsureSuccessStatusCode();
            using var cfgDoc = JsonDocument.Parse(await cfgResp.Content.ReadAsStringAsync(ct));
            if (cfgDoc.RootElement.TryGetProperty("active_configuration", out var ac))
                activeConfig = ac.GetString() ?? "unknown";
        }

        string? liveVisionSeat = null;
        var onlineGpus = new List<string>();
        using (var fsResp = await _http.GetAsync($"{_doorBaseUrl}/v1/platform/fleet-state", ct))
        {
            fsResp.EnsureSuccessStatusCode();
            using var fsDoc = JsonDocument.Parse(await fsResp.Content.ReadAsStringAsync(ct));
            if (fsDoc.RootElement.TryGetProperty("seats", out var seats) && seats.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in seats.EnumerateArray())
                {
                    bool online = s.TryGetProperty("online", out var on) && on.GetBoolean();
                    string name = s.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
                    if (!online || string.IsNullOrWhiteSpace(name)) continue;
                    if (name.Contains("fx99", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!name.Contains("perception", StringComparison.OrdinalIgnoreCase))
                        onlineGpus.Add(name);
                    // Strictly fail-closed: trust only live runtime-attested supports_vision from fleet-state.
                    bool attestedVision = s.TryGetProperty("supports_vision", out var sv)
                        && sv.ValueKind == JsonValueKind.True;
                    if (attestedVision)
                        liveVisionSeat = name;
                }
            }
        }

        var (percOk, percDetail) = await perception.CheckHealthAsync(ct);
        return new FleetVisionPosture(activeConfig, liveVisionSeat, onlineGpus, percOk, percDetail);
    }

    public async Task WaitForCard0NominalAsync(int maxWaitSec = 60, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < maxWaitSec)
        {
            try
            {
                using var fsResp = await _http.GetAsync($"{_doorBaseUrl}/v1/platform/fleet-state", ct);
                if (fsResp.IsSuccessStatusCode)
                {
                    using var fsDoc = JsonDocument.Parse(await fsResp.Content.ReadAsStringAsync(ct));
                    if (fsDoc.RootElement.TryGetProperty("card0", out var card0) && card0.ValueKind == JsonValueKind.Object)
                    {
                        string drain = card0.TryGetProperty("drain_state", out var ds) ? (ds.GetString() ?? "NOMINAL") : "NOMINAL";
                        bool admit = !card0.TryGetProperty("drain_admit_new_work", out var da) || da.ValueKind != JsonValueKind.False;
                        double powerW = card0.TryGetProperty("power_w", out var pw) && pw.ValueKind == JsonValueKind.Number ? pw.GetDouble() : 0;
                        if (admit
                            && !drain.Contains("HARD_DRAIN", StringComparison.OrdinalIgnoreCase)
                            && !drain.Contains("DRAIN", StringComparison.OrdinalIgnoreCase))
                        {
                            Console.WriteLine($"[Card0] drain_state={drain} admit={admit} power_w={powerW:F1}W — ready.");
                            return;
                        }
                        Console.WriteLine($"[Card0] Waiting for drain recovery: drain_state={drain} admit={admit} power_w={powerW:F1}W ({sw.Elapsed.TotalSeconds:F0}s/{maxWaitSec}s)...");
                    }
                    else
                    {
                        return;
                    }
                }
            }
            catch
            {
                // Transient telemetry read; retry briefly
            }
            await Task.Delay(TimeSpan.FromSeconds(3), ct);
        }
    }

    public async Task<FleetAuditOutcome> AuditLandmarkAsync(
        FleetVisionPosture posture,
        CatalogBuildingInfo catalog,
        string locDescription,
        PhotoCandidate photo,
        RegionColorSummary colorStats,
        ClipMaterialAudit clip,
        CancellationToken ct = default)
    {
        bool useDirectVlm = !string.IsNullOrWhiteSpace(posture.LiveVisionSeat);
        string auditMode = useDirectVlm ? "vlm_direct" : "clip_vit_l14+color_stats+door_llm";
        string requestModel = useDirectVlm ? posture.LiveVisionSeat! : "auto";

        string systemPrompt = """
            You are a rigorous architectural historian and material-fidelity auditor for ArchTwin 3D digital twins.
            Your job is to determine the REAL exterior surface materials of a historic US landmark from photographic evidence (CLIP ViT-L-14 scores, regional HSV/RGB wall & roof color statistics, Wikimedia photo metadata/description, and direct image if attached) and correct text-only catalog hallucinations.

            ALLOWED exterior wall materials (lower_mat, upper_mat, trim_mat):
            - painted_clapboard (white/light painted wood siding, e.g. Alaskan Russian Orthodox churches, New England clapboard, white wood octagon houses)
            - warm_plaster (white or warm buff/tan adobe stucco or lime plaster, e.g. Southwest missions like San Xavier del Bac, Santuario de Chimayo, white stucco capitols)
            - limestone (pale cream/off-white carved stone, neoclassical limestone/marble facades, smooth buff masonry)
            - brick (red/terracotta clay brick masonry, e.g. Fort Jefferson, Sixteenth Street Baptist Church, brick lighthouses)
            - stone (rough-cut gray/natural fieldstone or ashlar stone masonry)
            - concrete (light gray/buff concrete or cement-stucco coated masonry towers like Grosse Point Lighthouse)
            - timber (unpainted natural brown wood board siding)
            - log (rustic horizontal hewn logs)
            - barn_red (red-painted wood barn siding)
            - shingle (weathered cedar wood shingle walls)

            ALLOWED roof & dome materials (roof_mat, dome_mat):
            - copper_patina (green painted metal or oxidized green/teal verdigris copper roofs & onion domes, e.g. Alaskan Russian Orthodox churches)
            - terracotta (red clay tile or red-painted metal roofs, e.g. red conical lighthouse lantern roof)
            - slate (dark gray/blue-black slate)
            - metal (silver/gray/white standing-seam sheet metal)
            - shingle (weathered wood or asphalt shingles)
            - wrought_iron (black painted iron lighthouse lantern dome/gallery)
            - timber (natural wood roof)

            RULES:
            1. Trust the real photo's visual appearance (and CLIP ViT-L-14 + Wikimedia/Wikipedia architectural facts) OVER the previous text-only catalog guess and OVER noisy box-crop color telemetry.
            2. Do NOT rubber-stamp the old catalog material if the color photo shows white clapboard, white stucco, red brick, green metal roof, or black-and-white painted masonry.
            3. COLOR-FIDELITY PALETTE MAPPING: ArchTwin's 3D renderer shades each MaterialClass by its canonical color swatch:
               - ALWAYS use `copper_patina` (#529985 green) for ANY green-painted or green oxidized metal roof or dome (never `metal`, which renders silver-gray #7A8FA3!).
               - ALWAYS use `terracotta` (#C26140 red) for ANY red-painted metal roof or red clay tile roof (never `metal`!).
               - ALWAYS use `wrought_iron` (#38404A black) for ANY black iron lighthouse lantern/roof/dome.
               - Use `metal` (#7A8FA3) ONLY for silver, bare gray, or white standing-seam sheet metal roofs.
            4. Output ONLY a single valid JSON object (no markdown fences, no commentary) matching this exact schema:
            {
              "lower_mat": "<allowed_wall_material>",
              "upper_mat": "<allowed_wall_material>",
              "roof_mat": "<allowed_roof_material>",
              "dome_mat": "<allowed_roof_material_or_null>",
              "trim_mat": "<allowed_wall_material_or_wrought_iron>",
              "daymark_pattern": "none|horizontal_bands|spiral_bands",
              "albedo_tints": { "wall_exterior": "#RRGGBB", "roof_slope": "#RRGGBB" },
              "story_count": <int 1..5>,
              "window_bays": <int 0..9>,
              "confidence": <float 0.0..1.0>,
              "evidence_notes": "<concise 1-2 sentence justification citing what changed vs the old catalog guess>"
            }
            For `daymark_pattern`: ONLY set `horizontal_bands` or `spiral_bands` for painted striped lighthouses (e.g. Bodie Island horizontal, Cape Hatteras spiral); otherwise `"none"`.
            For `albedo_tints`: include optional `#RRGGBB` hex colors ONLY when the photo clearly shows a distinctive paint color (e.g. bright yellow stucco `#DFB654`, deep emerald roof `#0D704D`, pure white plaster `#F4EFE6`, warm ochre adobe `#C9A581`, barn red `#8F2E24`), otherwise `{}`.
            If the attached photo clearly depicts the WRONG landmark (or is an interior/map/unrelated photo), set `confidence` <= 0.40 and explain the mismatch in `evidence_notes`.
            """;

        string userPrompt = BuildEvidencePrompt(catalog, locDescription, photo, colorStats, clip);

        int schemaFailures = 0;
        string? repairFeedback = null;
        var sw = Stopwatch.StartNew();

        for (int attempt = 1; attempt <= 2; attempt++)
        {
            string promptText = repairFeedback is null
                ? userPrompt
                : $"{userPrompt}\n\nPREVIOUS OUTPUT FAILED CONTRACT VALIDATION: {repairFeedback}\nReturn ONLY valid JSON with strictly allowed material enum values.";

            object userContent = useDirectVlm
                ? BuildMultimodalContent(promptText, photo.LocalPath)
                : promptText;

            var body = new Dictionary<string, object?>
            {
                ["model"] = requestModel,
                ["temperature"] = 0.1,
                ["max_tokens"] = 1800,
                ["chat_template_kwargs"] = new Dictionary<string, object> { ["enable_thinking"] = false },
                ["messages"] = new object[]
                {
                    new Dictionary<string, object> { ["role"] = "system", ["content"] = systemPrompt },
                    new Dictionary<string, object> { ["role"] = "user", ["content"] = userContent },
                },
            };

            string bodyJson = JsonSerializer.Serialize(body);
            int[] drainBackoffSec = [6, 10, 14, 20, 25, 30];
            string respText = "";
            string seatHeader = "";
            bool gotSuccess = false;

            for (int drainTry = 0; drainTry <= drainBackoffSec.Length; drainTry++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, $"{_doorBaseUrl}/v1/chat/completions")
                {
                    Content = new StringContent(bodyJson, Encoding.UTF8, "application/json"),
                };
                req.Headers.Add("X-Hearth-Workload-Class", "bulk_evolution");

                using var resp = await _http.SendAsync(req, ct);
                respText = await resp.Content.ReadAsStringAsync(ct);
                if (resp.IsSuccessStatusCode)
                {
                    seatHeader = resp.Headers.TryGetValues("X-Hearth-Seat", out var sv) ? sv.FirstOrDefault() ?? "" : "";
                    gotSuccess = true;
                    break;
                }

                int code = (int)resp.StatusCode;
                bool isTransientDrain = code is 503 or 429;
                if (!isTransientDrain || drainTry == drainBackoffSec.Length)
                    throw new InvalidOperationException($"Door /v1/chat/completions failed ({code}): {respText}");

                int waitSec = drainBackoffSec[drainTry];
                string shortReason = respText.Contains("card0_thermal_contention_drain", StringComparison.OrdinalIgnoreCase)
                    ? "card0_thermal_contention_drain"
                    : respText.Contains("capacity_unavailable", StringComparison.OrdinalIgnoreCase)
                        ? "capacity_unavailable"
                        : $"HTTP {code}";
                Console.WriteLine($"  [DrainWait] {catalog.Id,-8} {shortReason} -> sleeping {waitSec}s (retry {drainTry + 1}/{drainBackoffSec.Length})...");
                await Task.Delay(TimeSpan.FromSeconds(waitSec), ct);
            }

            if (!gotSuccess)
                throw new InvalidOperationException($"Door /v1/chat/completions failed after drain retries: {respText}");

            using var doc = JsonDocument.Parse(respText);
            var root = doc.RootElement;
            string modelReturned = root.TryGetProperty("model", out var mp) ? (mp.GetString() ?? "") : "";
            string seatUsed = !string.IsNullOrWhiteSpace(seatHeader) ? seatHeader : modelReturned;
            int outTokens = root.TryGetProperty("usage", out var u) && u.TryGetProperty("completion_tokens", out var ctEl)
                ? ctEl.GetInt32()
                : 0;

            string content = root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
            string cleanedJson = ExtractJsonObject(content);

            if (TryValidateJudgment(cleanedJson, out var judgment, out string err))
            {
                sw.Stop();
                return new FleetAuditOutcome(
                    SeatUsed: string.IsNullOrWhiteSpace(seatUsed) ? requestModel : seatUsed,
                    AuditMode: auditMode,
                    Judgment: judgment!,
                    RawJson: cleanedJson,
                    OutputTokens: outTokens,
                    ElapsedMs: sw.ElapsedMilliseconds,
                    SchemaFailures: schemaFailures);
            }

            schemaFailures++;
            repairFeedback = err;
            Console.WriteLine($"  [SchemaRetry] {catalog.Id} attempt {attempt} failed validation: {err}");
        }

        throw new InvalidDataException($"Landmark '{catalog.Id}' failed VLM/LLM JSON contract after {schemaFailures} attempts: {repairFeedback}");
    }

    private static object[] BuildMultimodalContent(string promptText, string photoPath)
    {
        byte[] imgBytes = File.ReadAllBytes(photoPath);
        string mime = photoPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
        string dataUrl = $"data:{mime};base64,{Convert.ToBase64String(imgBytes)}";
        return
        [
            new Dictionary<string, object> { ["type"] = "text", ["text"] = promptText },
            new Dictionary<string, object>
            {
                ["type"] = "image_url",
                ["image_url"] = new Dictionary<string, string> { ["url"] = dataUrl },
            },
        ];
    }

    private static string BuildEvidencePrompt(
        CatalogBuildingInfo catalog,
        string locDescription,
        PhotoCandidate photo,
        RegionColorSummary color,
        ClipMaterialAudit clip)
    {
        var wallTop = string.Join(", ", clip.WallRankings.Take(5).Select(r => $"{r.Material}={r.Score:F4}"));
        var roofTop = string.Join(", ", clip.RoofRankings.Take(5).Select(r => $"{r.Material}={r.Score:F4}"));
        string descShort = locDescription.Length > 420 ? locDescription[..420] : locDescription;
        string wikiShort = photo.WikiExtract.Length > 750 ? photo.WikiExtract[..750] : photo.WikiExtract;

        return $"""
            LANDMARK: {catalog.Title} ({catalog.StateRegion})
            HABS ID: {catalog.Id} ({catalog.SurveyId})
            CURRENT TEXT-ONLY CATALOG GUESS (SUSPECT): archetype={catalog.Archetype}, primaryMaterial={catalog.PrimaryMaterial}, roofForm={catalog.RoofForm}
            LoC DESCRIPTION: {descShort}

            REAL COLOR PHOTO EVIDENCE ({photo.Source}, {photo.Width}x{photo.Height}, meanSat={color.OverallMeanSaturation:F3}, grayscale={color.IsLikelyGrayscale}):
            - File: {photo.PageTitle}
            - Wikimedia ImageDescription: {photo.Description}
            - Wikipedia Architectural Summary: {wikiShort}

            LOCAL CLIP ViT-L-14 MATERIAL SCORES (omen-perception :18099):
            - Top-5 Wall Candidates (wall crop + full): {wallTop}
            - Top-5 Roof Candidates (roof crop + full): {roofTop}
            - Aesthetic Score: {clip.AestheticScore:F3}

            REAL PHOTO REGIONAL HSV/RGB COLOR TELEMETRY (sky & foliage filtered):
            - WALL BAND ({color.WallBand.SampledPixels} px): dominant={color.WallBand.DominantHueBucket}, meanHex={color.WallBand.MeanHex}, lum={color.WallBand.MeanLuminance:F2}, sat={color.WallBand.MeanSaturation:F2}, white={color.WallBand.WhiteRatio:P0}, redBrick={color.WallBand.RedBrownBrickRatio:P0}, warmTan={color.WallBand.WarmTanAdobeRatio:P0}, coolGray={color.WallBand.CoolGrayRatio:P0}, dark={color.WallBand.DarkNeutralRatio:P0}
            - ROOF BAND ({color.RoofBand.SampledPixels} px): dominant={color.RoofBand.DominantHueBucket}, meanHex={color.RoofBand.MeanHex}, lum={color.RoofBand.MeanLuminance:F2}, sat={color.RoofBand.MeanSaturation:F2}, greenTeal={color.RoofBand.GreenTealRatio:P0}, redTerracotta={color.RoofBand.RedBrownBrickRatio:P0}, darkSlate={color.RoofBand.DarkNeutralRatio:P0}, white={color.RoofBand.WhiteRatio:P0}, coolGray={color.RoofBand.CoolGrayRatio:P0}

            Determine the verified exterior materials (lower_mat, upper_mat, roof_mat, dome_mat, trim_mat), story_count, window_bays, confidence, and evidence_notes.
            """;
    }

    private static string ExtractJsonObject(string raw)
    {
        string s = raw.Trim();
        // Strip <think>...</think> blocks if any model emits them
        s = Regex.Replace(s, @"<think>[\s\S]*?</think>", "", RegexOptions.IgnoreCase).Trim();
        if (s.StartsWith("```", StringComparison.Ordinal))
        {
            int firstNl = s.IndexOf('\n');
            if (firstNl >= 0) s = s[(firstNl + 1)..];
            int fenceEnd = s.LastIndexOf("```", StringComparison.Ordinal);
            if (fenceEnd >= 0) s = s[..fenceEnd];
            s = s.Trim();
        }
        int start = s.IndexOf('{');
        int end = s.LastIndexOf('}');
        return start >= 0 && end > start ? s[start..(end + 1)] : s;
    }

    private static bool TryValidateJudgment(string json, out VlmMaterialJudgment? judgment, out string error)
    {
        judgment = null;
        try
        {
            var parsed = JsonSerializer.Deserialize<VlmMaterialJudgment>(json, JsonOpts);
            if (parsed is null)
            {
                error = "Deserialized judgment was null";
                return false;
            }
            string lower = (parsed.LowerMat ?? "").Trim().ToLowerInvariant();
            string upper = (parsed.UpperMat ?? "").Trim().ToLowerInvariant();
            string roof = (parsed.RoofMat ?? "").Trim().ToLowerInvariant();
            string? dome = string.IsNullOrWhiteSpace(parsed.DomeMat) ? null : parsed.DomeMat.Trim().ToLowerInvariant();
            string? trim = string.IsNullOrWhiteSpace(parsed.TrimMat) ? null : parsed.TrimMat.Trim().ToLowerInvariant();

            if (!ValidWallMaterials.Contains(lower))
            {
                error = $"Invalid lower_mat '{lower}'. Must be one of: {string.Join(", ", ValidWallMaterials)}";
                return false;
            }
            if (!ValidWallMaterials.Contains(upper))
            {
                error = $"Invalid upper_mat '{upper}'. Must be one of: {string.Join(", ", ValidWallMaterials)}";
                return false;
            }
            if (!ValidRoofMaterials.Contains(roof))
            {
                error = $"Invalid roof_mat '{roof}'. Must be one of: {string.Join(", ", ValidRoofMaterials)}";
                return false;
            }
            if (dome is not null && !ValidRoofMaterials.Contains(dome) && !ValidWallMaterials.Contains(dome))
            {
                error = $"Invalid dome_mat '{dome}'.";
                return false;
            }
            if (!double.IsFinite(parsed.Confidence) || parsed.Confidence < 0.0 || parsed.Confidence > 1.0)
            {
                error = $"Invalid confidence {parsed.Confidence}; must be in [0.0, 1.0].";
                return false;
            }
            if (string.IsNullOrWhiteSpace(parsed.EvidenceNotes))
            {
                error = "evidence_notes must be non-empty.";
                return false;
            }

            string daymark = (parsed.DaymarkPattern ?? "none").Trim().ToLowerInvariant();
            if (daymark is not ("none" or "horizontal_bands" or "spiral_bands"))
                daymark = "none";

            var cleanTints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (parsed.AlbedoTints is not null)
            {
                foreach (var (k, v) in parsed.AlbedoTints)
                {
                    string hex = (v ?? "").Trim();
                    if (Regex.IsMatch(hex, @"^#[0-9A-Fa-f]{6}$"))
                        cleanTints[k.Trim().ToLowerInvariant()] = hex.ToUpperInvariant();
                }
            }

            string notes = parsed.EvidenceNotes.Trim();
            double conf = Math.Round(parsed.Confidence, 3);
            // Fail-closed self-contradiction guard: if the VLM itself notes a mismatched/non-exterior photo,
            // never allow conf >= 0.75 or daymark/tint overrides to leak into the catalog.
            if (Regex.IsMatch(notes,
                @"\b(not the target|rather than a close-up|does not depict|not a photograph of|wrong landmark|is a mismatch)\b|\(not\s+[A-Z]",
                RegexOptions.IgnoreCase))
            {
                conf = Math.Min(conf, 0.35);
                daymark = "none";
                cleanTints.Clear();
            }

            judgment = parsed with
            {
                LowerMat = lower,
                UpperMat = upper,
                RoofMat = roof,
                DomeMat = dome,
                TrimMat = trim,
                DaymarkPattern = daymark,
                AlbedoTints = cleanTints,
                StoryCount = Math.Clamp(parsed.StoryCount, 1, 5),
                WindowBays = Math.Clamp(parsed.WindowBays, 0, 9),
                Confidence = conf,
                EvidenceNotes = notes,
            };
            error = "";
            return true;
        }
        catch (Exception ex)
        {
            error = $"JSON parse error: {ex.Message}";
            return false;
        }
    }

    public void Dispose() => _http.Dispose();
}
