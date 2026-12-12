namespace ArchTwin.Vision.Oracle;

public static class VisionOracleSuites
{
    public const string ViewpointAlignmentHarness = """
        using ArchTwin.Core;
        using ArchTwin.Vision;

        namespace ArchTwin.Vision.OracleHarness;

        public static class Runner
        {
            public static (double Score, bool Passed, int Seeds, Dictionary<string, double> SeedScores, string Details) RunAll()
            {
                var seeds = new Dictionary<string, double>(StringComparer.Ordinal);
                var notes = new List<string>();

                // Seed 1: front_elevation -> ortho front view (yaw=0, pitch=0, ortho=true)
                {
                    var p = ViewpointAlignmentEngine.ResolveCamera("front_elevation", "eye_level", 18.0, 12.0, 10.0);
                    bool ok = string.Equals(p.ViewMode, "front", StringComparison.OrdinalIgnoreCase)
                        && p.IsOrtho && Math.Abs(p.YawRad) <= 0.05 && Math.Abs(p.PitchRad) <= 0.05
                        && p.Zoom >= 0.7 && p.Zoom <= 1.6;
                    seeds["s1_front_ortho"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s1_front_ortho failed: mode={p.ViewMode} ortho={p.IsOrtho} yaw={p.YawRad:F2} pitch={p.PitchRad:F2} zoom={p.Zoom:F2}");
                }

                // Seed 2: oblique_3q_left vs oblique_3q_right -> opposite signed yaw around +Z front, perspective iso
                {
                    var left = ViewpointAlignmentEngine.ResolveCamera("oblique_3q_left", "eye_level", 14.0, 22.0, 11.0);
                    var right = ViewpointAlignmentEngine.ResolveCamera("oblique_3q_right", "elevated", 14.0, 22.0, 11.0);
                    bool ok = string.Equals(left.ViewMode, "iso", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(right.ViewMode, "iso", StringComparison.OrdinalIgnoreCase)
                        && !left.IsOrtho && !right.IsOrtho
                        && left.YawRad * right.YawRad < -0.10
                        && Math.Abs(left.YawRad) is >= 0.35 and <= 1.05
                        && right.PitchRad > left.PitchRad + 0.08;
                    seeds["s2_oblique_symmetry"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s2_oblique_symmetry failed: L(yaw={left.YawRad:F2},p={left.PitchRad:F2}) R(yaw={right.YawRad:F2},p={right.PitchRad:F2})");
                }

                // Seed 3: side_elevation -> ~90deg yaw ortho
                {
                    var p = ViewpointAlignmentEngine.ResolveCamera("side_elevation", "eye_level", 24.0, 10.0, 8.0);
                    bool ok = p.IsOrtho && Math.Abs(Math.Abs(p.YawRad) - Math.PI / 2.0) <= 0.12 && Math.Abs(p.PitchRad) <= 0.08;
                    seeds["s3_side_ortho"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s3_side_ortho failed: ortho={p.IsOrtho} yaw={p.YawRad:F2} pitch={p.PitchRad:F2}");
                }

                // Seed 4: aerial_plan -> plan top-down view
                {
                    var p = ViewpointAlignmentEngine.ResolveCamera("aerial_plan", "elevated", 30.0, 28.0, 12.0);
                    bool ok = string.Equals(p.ViewMode, "plan", StringComparison.OrdinalIgnoreCase) && p.IsOrtho && p.PitchRad >= 1.25;
                    seeds["s4_aerial_plan"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s4_aerial_plan failed: mode={p.ViewMode} ortho={p.IsOrtho} pitch={p.PitchRad:F2}");
                }

                // Seed 5: 4_quad / habs_sheet -> 4-quad orthographic comparison sheet + tall lighthouse zoom adaptation
                {
                    var q = ViewpointAlignmentEngine.ResolveCamera("habs_sheet", "eye_level", 16.0, 14.0, 9.0);
                    var tall = ViewpointAlignmentEngine.ResolveCamera("oblique_3q_right", "eye_level", 8.0, 8.0, 34.0);
                    var wide = ViewpointAlignmentEngine.ResolveCamera("oblique_3q_right", "eye_level", 36.0, 14.0, 8.0);
                    bool ok = string.Equals(q.ViewMode, "4-quad", StringComparison.OrdinalIgnoreCase)
                        && tall.Zoom < wide.Zoom + 0.25 && tall.Zoom >= 0.55 && tall.Zoom <= 1.25;
                    seeds["s5_quad_and_tall"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s5_quad_and_tall failed: q={q.ViewMode} tallZoom={tall.Zoom:F2} wideZoom={wide.Zoom:F2}");
                }

                // Seed 6: BuildAblationSchedule produces deterministic 4-view comparison plan + unknown viewpoint safe fallback
                {
                    var sched = ViewpointAlignmentEngine.BuildAblationSchedule("oblique_3q_left", "eye_level", 16.0, 12.0, 10.0);
                    var fallback = ViewpointAlignmentEngine.ResolveCamera("weird_unknown_angle", "unknown", 0.0, -5.0, 0.0);
                    var labels = sched.Select(x => x.Label).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    bool ok = sched.Count >= 3 && labels.Count == sched.Count
                        && sched.Any(x => x.ViewMode.Equals("iso", StringComparison.OrdinalIgnoreCase))
                        && sched.Any(x => x.ViewMode.Equals("front", StringComparison.OrdinalIgnoreCase))
                        && sched.Any(x => x.ViewMode.Equals("4-quad", StringComparison.OrdinalIgnoreCase))
                        && double.IsFinite(fallback.YawRad) && double.IsFinite(fallback.PitchRad) && fallback.Zoom > 0.4;
                    seeds["s6_schedule_and_safety"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s6_schedule_and_safety failed: count={sched.Count} modes=[{string.Join(",", sched.Select(x => x.ViewMode))}]");
                }

                double score = seeds.Values.Average();
                bool passed = seeds.Values.All(v => v >= 0.99);
                return (score, passed, seeds.Count, seeds, notes.Count == 0 ? "all 6 viewpoint seeds ok" : string.Join("; ", notes));
            }
        }
        """;

    public const string CriticPatcherHarness = """"
        using ArchTwin.Core;
        using ArchTwin.Vision;

        namespace ArchTwin.Vision.OracleHarness;

        public static class Runner
        {
            public static (double Score, bool Passed, int Seeds, Dictionary<string, double> SeedScores, string Details) RunAll()
            {
                var seeds = new Dictionary<string, double>(StringComparer.Ordinal);
                var notes = new List<string>();

                // Seed 1: Parse clean JSON with valid materials, silhouette roof_form, daymark, hex tints
                {
                    string json = """
                        {
                          "material_score": 2.0,
                          "silhouette_score": 2.5,
                          "facade_rhythm_score": 3.5,
                          "viewpoint": "oblique_3q_left",
                          "confidence": 0.92,
                          "lower_mat": "painted_clapboard",
                          "upper_mat": "painted_clapboard",
                          "roof_mat": "copper_patina",
                          "dome_mat": "wrought_iron",
                          "roof_form": "gable",
                          "daymark_pattern": "none",
                          "albedo_tints": { "roof_slope": "#0E6E4E", "wall_exterior": "#F2EFE9" },
                          "critique": "Change hip roof to gable nave and paint walls white clapboard."
                        }
                        """;
                    bool ok = VisualCriticPatcher.TryParseCritique(json, out var critique, out string err)
                        && critique is not null
                        && string.Equals(critique.RoofForm, "gable", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(critique.LowerMat, MaterialClass.PaintedClapboard, StringComparison.OrdinalIgnoreCase)
                        && critique.AlbedoTints.TryGetValue("roof_slope", out var hex) && hex.Equals("#0E6E4E", StringComparison.OrdinalIgnoreCase)
                        && Math.Abs(critique.CompositeScore - (2.0 * 0.4 + 2.5 * 0.4 + 3.5 * 0.2)) < 0.05;
                    seeds["s1_parse_valid"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s1_parse_valid failed: err={err}");
                }

                // Seed 2: Fail-loud rejection of invalid material enum or malformed hex tint
                {
                    string badMat = """{"material_score":3,"silhouette_score":3,"facade_rhythm_score":3,"viewpoint":"iso","confidence":0.9,"lower_mat":"unobtanium","upper_mat":"brick","roof_mat":"metal","critique":"bad"}""";
                    string badHex = """{"material_score":3,"silhouette_score":3,"facade_rhythm_score":3,"viewpoint":"iso","confidence":0.9,"lower_mat":"brick","upper_mat":"brick","roof_mat":"metal","albedo_tints":{"wall_exterior":"not-a-hex"},"critique":"bad hex"}""";
                    bool r1 = !VisualCriticPatcher.TryParseCritique(badMat, out _, out string e1) && !string.IsNullOrWhiteSpace(e1);
                    bool r2 = !VisualCriticPatcher.TryParseCritique(badHex, out _, out string e2) && !string.IsNullOrWhiteSpace(e2);
                    bool ok = r1 && r2;
                    seeds["s2_fail_loud"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s2_fail_loud failed: badMatRejected={r1} badHexRejected={r2}");
                }

                // Seed 3: Markdown fence & <think> stripping tolerance
                {
                    string wrapped = "<think>comparing photo and render</think>\n```json\n{\"material_score\":4.5,\"silhouette_score\":4.0,\"facade_rhythm_score\":4.0,\"viewpoint\":\"front_elevation\",\"confidence\":0.94,\"lower_mat\":\"brick\",\"upper_mat\":\"brick\",\"roof_mat\":\"terracotta\",\"daymark_pattern\":\"horizontal_bands\",\"critique\":\"striped brick lighthouse\"}\n```";
                    bool ok = VisualCriticPatcher.TryParseCritique(wrapped, out var c, out _)
                        && c is not null
                        && string.Equals(c.DaymarkPattern, "horizontal_bands", StringComparison.OrdinalIgnoreCase)
                        && c.CompositeScore >= 4.0;
                    seeds["s3_fence_strip"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add("s3_fence_strip failed");
                }

                // Seed 4: ApplyPatch updates footprint materials, roof form, dome, and provenance tags cleanly
                {
                    var prov = new ProvenanceReceipt("LoC HABS", "HABS TEST-1", "test01", "https://example.test", "PD", "Sheet 1", 0, 25, "PARAMETRIC_ESTIMATE", "test", ["church"], "2026-12-12T00:00:00Z");
                    var ext = new ExtravagantFeatureSpec(Archetype: "church", HasOnionDome: true, DomeMaterial: MaterialClass.CopperPatina);
                    var fp = new MassingFootprintInput("test01", "Test Church", "Sub", 16, 12, 5.5, 8.5, "x", "hip", MaterialClass.Timber, MaterialClass.Concrete, MaterialClass.Shingle, true, false, false, null, 0, true, [], null, prov, ext);
                    string json = """{"material_score":4.8,"silhouette_score":4.6,"facade_rhythm_score":4.2,"viewpoint":"oblique_3q_left","confidence":0.95,"lower_mat":"painted_clapboard","upper_mat":"painted_clapboard","roof_mat":"copper_patina","dome_mat":"wrought_iron","roof_form":"gable","daymark_pattern":"none","albedo_tints":{"roof_slope":"#0E6E4E"},"critique":"gable church white walls green roof"}""";
                    VisualCriticPatcher.TryParseCritique(json, out var critique, out _);
                    var patched = VisualCriticPatcher.ApplyPatch(fp, critique!, minConfidence: 0.75);
                    bool ok = patched.LowerWallMaterial == MaterialClass.PaintedClapboard
                        && patched.UpperWallMaterial == MaterialClass.PaintedClapboard
                        && patched.RoofMaterial == MaterialClass.CopperPatina
                        && patched.RoofForm == "gable"
                        && patched.Extravagant?.DomeMaterial == MaterialClass.WroughtIron
                        && patched.Provenance.EvidenceTags.Any(t => t.StartsWith("critic_", StringComparison.OrdinalIgnoreCase));
                    seeds["s4_apply_patch"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s4_apply_patch failed: low={patched.LowerWallMaterial} roof={patched.RoofMaterial} form={patched.RoofForm} dome={patched.Extravagant?.DomeMaterial}");
                }

                // Seed 5: Low confidence (< 0.75) refuses mutation cleanly (returns original footprint)
                {
                    var prov = new ProvenanceReceipt("LoC HABS", "HABS TEST-2", "test02", "https://example.test", "PD", "Sheet 1", 0, 25, "PARAMETRIC_ESTIMATE", "test", ["church"], "2026-12-12T00:00:00Z");
                    var fp = new MassingFootprintInput("test02", "Test", "Sub", 12, 10, 5, 7, "x", "hip", MaterialClass.Stone, MaterialClass.Stone, MaterialClass.Slate, true, false, false, null, 0, true, [], null, prov, null);
                    string json = """{"material_score":4.0,"silhouette_score":4.0,"facade_rhythm_score":4.0,"viewpoint":"iso","confidence":0.55,"lower_mat":"brick","upper_mat":"brick","roof_mat":"terracotta","roof_form":"gable","critique":"uncertain"}""";
                    VisualCriticPatcher.TryParseCritique(json, out var critique, out _);
                    var unchanged = VisualCriticPatcher.ApplyPatch(fp, critique!, minConfidence: 0.75);
                    bool ok = unchanged.LowerWallMaterial == MaterialClass.Stone && unchanged.RoofForm == "hip";
                    seeds["s5_conf_gate"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add("s5_conf_gate failed: low-confidence patch mutated footprint");
                }

                // Seed 6: Monotonic acceptance gate rejects score regressions or non-watertight candidates
                {
                    bool acceptBetter = VisualCriticPatcher.ShouldAcceptRevision(beforeComposite: 2.4, afterComposite: 3.9, isWatertight: true, minGain: 0.25);
                    bool rejectWorse = !VisualCriticPatcher.ShouldAcceptRevision(beforeComposite: 3.9, afterComposite: 3.5, isWatertight: true, minGain: 0.25);
                    bool rejectLeak = !VisualCriticPatcher.ShouldAcceptRevision(beforeComposite: 2.0, afterComposite: 4.8, isWatertight: false, minGain: 0.25);
                    bool ok = acceptBetter && rejectWorse && rejectLeak;
                    seeds["s6_monotonic_gate"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s6_monotonic_gate failed: better={acceptBetter} worse={rejectWorse} leak={rejectLeak}");
                }

                double score = seeds.Values.Average();
                bool passed = seeds.Values.All(v => v >= 0.99);
                return (score, passed, seeds.Count, seeds, notes.Count == 0 ? "all 6 critic-patcher seeds ok" : string.Join("; ", notes));
            }
        }
        """";

    public const string DriftRankerHarness = """
        using ArchTwin.Vision;

        namespace ArchTwin.Vision.OracleHarness;

        public static class Runner
        {
            public static (double Score, bool Passed, int Seeds, Dictionary<string, double> SeedScores, string Details) RunAll()
            {
                var seeds = new Dictionary<string, double>(StringComparer.Ordinal);
                var notes = new List<string>();

                // Seed 1: Exact cosine similarity & drift math (identical=0.0, orthogonal=1.0, opposite=2.0)
                {
                    float[] a = [1f, 0f, 0f];
                    float[] b = [1f, 0f, 0f];
                    float[] c = [0f, 1f, 0f];
                    float[] d = [-1f, 0f, 0f];
                    double dSame = CatalogDriftRanker.ComputeDrift(a, b);
                    double dOrtho = CatalogDriftRanker.ComputeDrift(a, c);
                    double dOpp = CatalogDriftRanker.ComputeDrift(a, d);
                    bool ok = Math.Abs(dSame - 0.0) < 1e-4 && Math.Abs(dOrtho - 1.0) < 1e-4 && Math.Abs(dOpp - 2.0) < 1e-4;
                    seeds["s1_drift_math"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s1_drift_math failed: same={dSame:F4} ortho={dOrtho:F4} opp={dOpp:F4}");
                }

                // Seed 2: Top-K deterministic worst-drift ranking (highest drift first, tie-break by ItemId)
                {
                    var items = new[]
                    {
                        new DriftSample("b_mid", "Mid", 0.50, false),
                        new DriftSample("c_worst", "Worst", 0.72, false),
                        new DriftSample("a_good", "Good", 0.28, false),
                        new DriftSample("d_verified", "Already VLM", 0.85, true),
                        new DriftSample("a_tie", "Tie A", 0.72, false),
                    };
                    var ranked = CatalogDriftRanker.RankWorstUnverified(items, topK: 3);
                    bool ok = ranked.Count == 3
                        && ranked[0].ItemId == "a_tie"
                        && ranked[1].ItemId == "c_worst"
                        && ranked[2].ItemId == "b_mid"
                        && ranked.All(x => !x.AlreadyVlmVerified);
                    seeds["s2_rank_top_k"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s2_rank_top_k failed: got=[{string.Join(",", ranked.Select(x => x.ItemId))}]");
                }

                // Seed 3: Bounded C=2 parallel execution respects maxConcurrency=2 strictly
                {
                    int current = 0, maxSeen = 0;
                    var ids = Enumerable.Range(0, 10).Select(i => $"id{i:D2}").ToList();
                    var res = CatalogDriftRanker.RunBoundedAsync(ids, maxConcurrency: 2, async (id, ct) =>
                    {
                        int cNow = Interlocked.Increment(ref current);
                        int prev;
                        do { prev = maxSeen; if (cNow <= prev) break; } while (Interlocked.CompareExchange(ref maxSeen, cNow, prev) != prev);
                        await Task.Delay(12, ct);
                        Interlocked.Decrement(ref current);
                        return id.ToUpperInvariant();
                    }).GetAwaiter().GetResult();
                    bool ok = res.Count == 10 && maxSeen <= 2 && maxSeen >= 2 && res[0] == "ID00" && res[9] == "ID09";
                    seeds["s3_bounded_c2"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s3_bounded_c2 failed: count={res.Count} maxSeen={maxSeen}");
                }

                // Seed 4: SMED break-even recommendation (worth shifting for large batch, NOT worth shifting for tiny 1-2 item batch)
                {
                    var tiny = CatalogDriftRanker.EvaluateSmedBatch(candidateCount: 2, secPerImageAtC2: 2.4, smedRoundTripSec: 200.0);
                    var big = CatalogDriftRanker.EvaluateSmedBatch(candidateCount: 40, secPerImageAtC2: 2.4, smedRoundTripSec: 200.0);
                    bool ok = !tiny.ShouldShiftNow && big.ShouldShiftNow
                        && big.EstimatedTotalSeconds > 280.0 && big.EstimatedTotalSeconds < 320.0
                        && big.AmortizedSecPerImage < tiny.AmortizedSecPerImage;
                    seeds["s4_smed_breakeven"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s4_smed_breakeven failed: tiny={tiny.ShouldShiftNow} big={big.ShouldShiftNow} bigSec={big.EstimatedTotalSeconds:F1}");
                }

                // Seed 5: Safe handling of zero/mismatched vectors
                {
                    bool threwOrClamped = false;
                    try
                    {
                        double v = CatalogDriftRanker.ComputeDrift([0f, 0f], [0f, 0f]);
                        threwOrClamped = double.IsFinite(v) && v >= 0.0 && v <= 2.0;
                    }
                    catch (ArgumentException) { threwOrClamped = true; }
                    bool mismatchCaught = false;
                    try { CatalogDriftRanker.ComputeDrift([1f, 0f], [1f]); }
                    catch (ArgumentException) { mismatchCaught = true; }
                    bool ok = threwOrClamped && mismatchCaught;
                    seeds["s5_edge_safety"] = ok ? 1.0 : 0.0;
                    if (!ok) notes.Add($"s5_edge_safety failed: zeroSafe={threwOrClamped} mismatchCaught={mismatchCaught}");
                }

                double score = seeds.Values.Average();
                bool passed = seeds.Values.All(v => v >= 0.99);
                return (score, passed, seeds.Count, seeds, notes.Count == 0 ? "all 5 drift-ranker seeds ok" : string.Join("; ", notes));
            }
        }
        """;
}
