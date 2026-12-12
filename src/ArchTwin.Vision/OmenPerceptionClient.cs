using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ArchTwin.Core;

namespace ArchTwin.Vision;

/// <summary>
/// Client for local CPU omen-perception (http://127.0.0.1:18099):
/// CLIP ViT-L-14 zero-shot material scoring, 768-d visual drift cosine similarity, and Tesseract 5.5 OCR.
/// </summary>
public sealed class OmenPerceptionClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;

    public static readonly (string Material, string Prompt)[] WallPrompts =
    [
        (MaterialClass.PaintedClapboard, "photograph of a historic building with bright white painted horizontal wooden clapboard siding walls"),
        (MaterialClass.WarmPlaster, "photograph of a historic mission or adobe church with white or warm tan stucco plaster walls"),
        (MaterialClass.Brick, "photograph of a historic building with red clay brick masonry exterior walls"),
        (MaterialClass.Limestone, "photograph of a grand neoclassical building with pale white carved limestone or marble columns and walls"),
        (MaterialClass.Stone, "photograph of a historic building with rough gray natural stone masonry walls"),
        (MaterialClass.Concrete, "photograph of a light gray or buff smooth concrete stucco coated lighthouse tower"),
        (MaterialClass.Timber, "photograph of a historic building with unpainted dark brown raw wood board siding"),
        (MaterialClass.Log, "photograph of a rustic cabin with unpainted brown horizontal round logs"),
        (MaterialClass.BarnRed, "photograph of a red painted wooden barn exterior"),
        (MaterialClass.Shingle, "photograph of a house clad in unpainted weathered gray-brown wood cedar shingles"),
    ];

    public static readonly (string Material, string Prompt)[] RoofPrompts =
    [
        (MaterialClass.CopperPatina, "building with a vivid green painted metal roof or verdigris green copper roof and dome"),
        (MaterialClass.Terracotta, "building with a red clay tile roof or bright red painted metal roof"),
        (MaterialClass.Metal, "building with a silver gray standing seam sheet metal roof"),
        (MaterialClass.Slate, "building with a dark charcoal blue-gray stone slate roof"),
        (MaterialClass.Shingle, "building with a weathered brown or gray asphalt or wood shingle roof"),
        (MaterialClass.WroughtIron, "black painted cast iron lighthouse lantern dome and black metal gallery"),
        (MaterialClass.Timber, "building with unpainted brown wood plank roof eaves"),
    ];

    public OmenPerceptionClient(string baseUrl = "http://127.0.0.1:18099")
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    }

    public async Task<(bool Ok, string Detail)> CheckHealthAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync($"{_baseUrl}/health", ct);
            string body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) return (false, $"HTTP {(int)resp.StatusCode}: {body}");
            using var doc = JsonDocument.Parse(body);
            string status = doc.RootElement.TryGetProperty("status", out var s) ? (s.GetString() ?? "") : "";
            string tess = doc.RootElement.TryGetProperty("tesseract", out var t) ? (t.GetString() ?? "") : "";
            double ips = doc.RootElement.TryGetProperty("images_per_second", out var r) ? r.GetDouble() : 0.0;
            return (status == "ok", $"CLIP ViT-L-14 + {tess} ({ips:F2} img/s CPU, 0 MiB B70 VRAM)");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(double Aesthetic, double? ClipScore, float[]? Embedding, double DurationMs)> ScoreImageAsync(
        string imagePath,
        string? prompt = null,
        bool returnEmbedding = false,
        CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object?>
        {
            ["image"] = Path.GetFullPath(imagePath),
            ["return_embedding"] = returnEmbedding,
        };
        if (!string.IsNullOrWhiteSpace(prompt))
            payload["prompt"] = prompt;

        string jsonBody = JsonSerializer.Serialize(payload);
        using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        using var resp = await _http.PostAsync($"{_baseUrl}/score", content, ct);
        string raw = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"omen-perception /score failed ({(int)resp.StatusCode}): {raw}");

        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        double aesthetic = root.TryGetProperty("aesthetic", out var a) && a.ValueKind == JsonValueKind.Number ? a.GetDouble() : 0.0;
        double? clip = root.TryGetProperty("clip", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetDouble() : null;
        double dur = root.TryGetProperty("duration_ms", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0.0;

        float[]? emb = null;
        if (returnEmbedding && root.TryGetProperty("embedding", out var e) && e.ValueKind == JsonValueKind.Array)
        {
            emb = new float[e.GetArrayLength()];
            int idx = 0;
            foreach (var v in e.EnumerateArray())
                emb[idx++] = v.GetSingle();
        }
        return (aesthetic, clip, emb, dur);
    }

    public async Task<(string Text, double DurationMs)> OcrImageAsync(string imagePath, CancellationToken ct = default)
    {
        var payload = new { image = Path.GetFullPath(imagePath), psm = 6, language = "eng" };
        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var resp = await _http.PostAsync($"{_baseUrl}/ocr", content, ct);
        string raw = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"omen-perception /ocr failed ({(int)resp.StatusCode}): {raw}");

        using var doc = JsonDocument.Parse(raw);
        string text = doc.RootElement.TryGetProperty("text", out var t) ? (t.GetString() ?? "") : "";
        double dur = doc.RootElement.TryGetProperty("duration_ms", out var d) ? d.GetDouble() : 0.0;
        return (text, dur);
    }

    /// <summary>
    /// Scores whether a Wikimedia candidate is a real color exterior building photograph (vs interior/drawing/map).
    /// </summary>
    public async Task<(double ExteriorScore, double Aesthetic)> ScoreExteriorCandidateAsync(string imagePath, CancellationToken ct = default)
    {
        var pos = await ScoreImageAsync(
            imagePath,
            "full color daytime exterior photograph of a historic building facade and roof outdoors",
            returnEmbedding: false,
            ct);
        var neg = await ScoreImageAsync(
            imagePath,
            "indoor interior room or black and white archival architectural drawing or floor plan or street sign",
            returnEmbedding: false,
            ct);
        double extScore = (pos.ClipScore ?? 0.0) - 0.75 * (neg.ClipScore ?? 0.0);
        return (Math.Round(extScore, 4), Math.Round(pos.Aesthetic, 3));
    }

    /// <summary>
    /// Runs zero-shot CLIP ViT-L-14 material scoring over ArchTwin's canonical exterior wall and roof MaterialClasses
    /// using both full-image context and dedicated wall-band / roof-band crops.
    /// </summary>
    public async Task<ClipMaterialAudit> ClassifyMaterialsAsync(
        string fullImagePath,
        string wallCropPath,
        string roofCropPath,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        // Capture full-image 768-d CLIP embedding & aesthetic score first
        var baseRes = await ScoreImageAsync(fullImagePath, prompt: null, returnEmbedding: true, ct);
        float[] photoEmb = baseRes.Embedding ?? throw new InvalidOperationException("omen-perception returned null embedding");

        // Score wall material prompts on wall crop (0.65 weight) + full image (0.35 weight)
        var wallScores = new List<ScoredLabel>(WallPrompts.Length);
        foreach (var (mat, prompt) in WallPrompts)
        {
            var cropRes = await ScoreImageAsync(wallCropPath, prompt, returnEmbedding: false, ct);
            var fullRes = await ScoreImageAsync(fullImagePath, prompt, returnEmbedding: false, ct);
            double combined = 0.65 * (cropRes.ClipScore ?? 0.0) + 0.35 * (fullRes.ClipScore ?? 0.0);
            wallScores.Add(new ScoredLabel(mat, Math.Round(combined, 4), prompt));
        }
        wallScores.Sort((a, b) => b.Score.CompareTo(a.Score));

        // Score roof material prompts on roof crop (0.70 weight) + full image (0.30 weight)
        var roofScores = new List<ScoredLabel>(RoofPrompts.Length);
        foreach (var (mat, prompt) in RoofPrompts)
        {
            var cropRes = await ScoreImageAsync(roofCropPath, prompt, returnEmbedding: false, ct);
            var fullRes = await ScoreImageAsync(fullImagePath, prompt, returnEmbedding: false, ct);
            double combined = 0.70 * (cropRes.ClipScore ?? 0.0) + 0.30 * (fullRes.ClipScore ?? 0.0);
            roofScores.Add(new ScoredLabel(mat, Math.Round(combined, 4), prompt));
        }
        roofScores.Sort((a, b) => b.Score.CompareTo(a.Score));

        sw.Stop();
        double wallMargin = wallScores.Count >= 2 ? Math.Round(wallScores[0].Score - wallScores[1].Score, 4) : 0.0;
        double roofMargin = roofScores.Count >= 2 ? Math.Round(roofScores[0].Score - roofScores[1].Score, 4) : 0.0;

        return new ClipMaterialAudit(
            TopWallMaterial: wallScores[0].Material,
            TopWallMargin: wallMargin,
            WallRankings: wallScores,
            TopRoofMaterial: roofScores[0].Material,
            TopRoofMargin: roofMargin,
            RoofRankings: roofScores,
            AestheticScore: Math.Round(baseRes.Aesthetic, 3),
            PhotoEmbedding: photoEmb,
            ElapsedMs: Math.Round(sw.Elapsed.TotalMilliseconds, 1));
    }

    public async Task<(double CosineSim, double DriftScore)> ComputeDriftAsync(
        float[] realPhotoEmbedding,
        string thumb3dPath,
        CancellationToken ct = default)
    {
        var thumbRes = await ScoreImageAsync(thumb3dPath, prompt: null, returnEmbedding: true, ct);
        float[] thumbEmb = thumbRes.Embedding ?? throw new InvalidOperationException("omen-perception returned null embedding for 3D thumb");
        double sim = ComputeCosineSimilarity(realPhotoEmbedding, thumbEmb);
        double drift = Math.Clamp(1.0 - sim, 0.0, 2.0);
        return (Math.Round(sim, 4), Math.Round(drift, 4));
    }

    public static double ComputeCosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length || a.Length == 0)
            throw new InvalidOperationException($"Embedding dimension mismatch: {a.Length} vs {b.Length}");
        double dot = 0, na = 0, nb = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * (double)b[i];
            na += a[i] * (double)a[i];
            nb += b[i] * (double)b[i];
        }
        double denom = Math.Sqrt(na) * Math.Sqrt(nb);
        return denom > 1e-12 ? dot / denom : 0.0;
    }

    public void Dispose() => _http.Dispose();
}
