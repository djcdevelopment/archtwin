using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArchTwin.Vision;

/// <summary>
/// Polite, rate-limited Wikimedia Commons & Wikipedia lead-photo fetcher.
/// Selects genuine color exterior photographs using grayscale filtering + CLIP ViT-L-14 exterior scoring.
/// Never bypasses CAPTCHAs or rate limits.
/// </summary>
public sealed class WikimediaPhotoFetcher : IDisposable
{
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _rateLock = new(1, 1);
    private DateTime _lastRequestUtc = DateTime.MinValue;
    private static readonly TimeSpan MinDelay = TimeSpan.FromMilliseconds(1150);

    private static readonly Regex BadTitleRegex = new(
        @"\b(interior|nave|altar|plan|floor\s*plan|elevation|section|sheet\s+\d|habs|haer|map|plaque|sign|marker|grave|cemetery|portrait|logo|seal|flag|stamp|diagram|blueprint|pdf|djvu)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex HtmlTagRegex = new(@"<[^>]+>", RegexOptions.Compiled);

    public WikimediaPhotoFetcher()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = true };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "ArchTwinVisionPilot/0.1 (https://github.com/djcdevelopment/archtwin; sovereign local research)");
    }

    public async Task<PhotoCandidate> FetchBestExteriorColorPhotoAsync(
        PilotTarget target,
        string expectedStateRegion,
        string cacheDir,
        OmenPerceptionClient perception,
        CancellationToken ct = default)
    {
        Directory.CreateDirectory(cacheDir);
        string metaCachePath = Path.Combine(cacheDir, "selected_photo.json");
        if (File.Exists(metaCachePath))
        {
            var cached = JsonSerializer.Deserialize<PhotoCandidate>(await File.ReadAllTextAsync(metaCachePath, ct));
            if (cached is not null && File.Exists(cached.LocalPath))
            {
                Console.WriteLine($"  [Cache] Using cached color photo: {Path.GetFileName(cached.LocalPath)} ({cached.Source})");
                return cached;
            }
        }

        var rawCandidates = new List<RawCandidate>();
        string wikiExtract = "";

        // 1. Wikipedia lead image + architectural summary (state-verified to avoid cross-country/wrong-landmark hits)
        var (wikiCand, extract) = await TryFetchWikipediaLeadAsync(target.WikiTitleHint, expectedStateRegion, ct);
        if (!string.IsNullOrWhiteSpace(extract))
            wikiExtract = extract;
        if (wikiCand is not null)
        {
            rawCandidates.Add(wikiCand);
            // Fast path: evaluate Wikipedia's editor-curated color lead photo first; if crisp color exterior, skip extra Commons calls!
            var fastWiki = await TryEvaluateCandidateAsync(wikiCand, wikiExtract, cacheDir, 1, perception, ct);
            if (fastWiki is not null && !fastWiki.IsGrayscale && fastWiki.ExteriorScore >= 0.08)
            {
                string fastExt = Path.GetExtension(fastWiki.LocalPath);
                string fastPhotoPath = Path.Combine(cacheDir, $"real_photo{fastExt}");
                File.Copy(fastWiki.LocalPath, fastPhotoPath, overwrite: true);
                var selectedFast = fastWiki with { LocalPath = fastPhotoPath };
                await File.WriteAllTextAsync(
                    metaCachePath,
                    JsonSerializer.Serialize(selectedFast, new JsonSerializerOptions { WriteIndented = true }),
                    ct);
                return selectedFast;
            }
        }

        // 2. Wikimedia Commons bitmap exterior search (only when Wikipedia lead was missing, B&W, or low exterior score)
        var commonsCands = await SearchCommonsBitmapsAsync(target.SearchQuery, ct);
        foreach (var c in commonsCands)
        {
            if (rawCandidates.All(existing => !string.Equals(existing.ImageUrl, c.ImageUrl, StringComparison.OrdinalIgnoreCase)))
                rawCandidates.Add(c with { WikiExtract = wikiExtract });
        }

        if (rawCandidates.Count == 0)
            throw new InvalidOperationException($"No Wikimedia photo candidates found for '{target.ItemId}' ({target.SearchQuery})");

        var evaluated = new List<PhotoCandidate>();
        int idx = 0;
        foreach (var rc in rawCandidates.Take(4))
        {
            idx++;
            var ev = await TryEvaluateCandidateAsync(rc, wikiExtract, cacheDir, idx, perception, ct);
            if (ev is not null) evaluated.Add(ev);
        }

        if (evaluated.Count == 0)
            throw new InvalidOperationException($"All Wikimedia photo downloads failed for '{target.ItemId}'");

        // Prefer color exterior photos first; fallback to highest exterior score only if all are B&W
        var colorPhotos = evaluated.Where(c => !c.IsGrayscale).ToList();
        var pool = colorPhotos.Count > 0 ? colorPhotos : evaluated;
        var winner = pool.OrderByDescending(c => c.ExteriorScore).ThenByDescending(c => c.AestheticScore).First();

        string canonicalExt = Path.GetExtension(winner.LocalPath);
        string finalPhotoPath = Path.Combine(cacheDir, $"real_photo{canonicalExt}");
        File.Copy(winner.LocalPath, finalPhotoPath, overwrite: true);
        var selected = winner with { LocalPath = finalPhotoPath };

        await File.WriteAllTextAsync(
            metaCachePath,
            JsonSerializer.Serialize(selected, new JsonSerializerOptions { WriteIndented = true }),
            ct);
        return selected;
    }

    private async Task<PhotoCandidate?> TryEvaluateCandidateAsync(
        RawCandidate rc,
        string wikiExtract,
        string cacheDir,
        int idx,
        OmenPerceptionClient perception,
        CancellationToken ct)
    {
        string ext = rc.Mime.Contains("png", StringComparison.OrdinalIgnoreCase) ? ".png" : ".jpg";
        string localPath = Path.Combine(cacheDir, $"cand_{idx}{ext}");
        try
        {
            byte[] bytes = await GetBytesPoliteAsync(rc.ImageUrl, ct);
            if (bytes.Length < 4096) return null;
            await File.WriteAllBytesAsync(localPath, bytes, ct);

            var (meanSat, isGray, w, h) = ImageRegionAnalyzer.InspectColorfulness(localPath);
            var (extScore, aesthetic) = await perception.ScoreExteriorCandidateAsync(localPath, ct);
            double bonus = rc.Source == "wikipedia_commons_lead" ? 0.035 : 0.0;
            double colorPenalty = isGray ? -0.25 : 0.0;
            double effectiveScore = Math.Round(extScore + bonus + colorPenalty, 4);

            return new PhotoCandidate(
                Source: rc.Source,
                PageTitle: rc.PageTitle,
                ImageUrl: rc.ImageUrl,
                License: rc.License,
                Attribution: rc.Attribution,
                Description: rc.Description,
                WikiExtract: string.IsNullOrWhiteSpace(rc.WikiExtract) ? wikiExtract : rc.WikiExtract,
                Width: w,
                Height: h,
                LocalPath: localPath,
                MeanSaturation: meanSat,
                IsGrayscale: isGray,
                ExteriorScore: effectiveScore,
                AestheticScore: aesthetic);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [Warn] Skipping candidate {rc.PageTitle}: {ex.Message}");
            return null;
        }
    }

    private sealed record RawCandidate(
        string Source,
        string PageTitle,
        string ImageUrl,
        string Mime,
        string License,
        string Attribution,
        string Description,
        string WikiExtract);

    private async Task<(RawCandidate? Candidate, string Extract)> TryFetchWikipediaLeadAsync(
        string query,
        string expectedStateRegion,
        CancellationToken ct)
    {
        string url = "https://en.wikipedia.org/w/api.php?action=query&generator=search&gsrlimit=4"
            + $"&gsrsearch={Uri.EscapeDataString(query)}"
            + "&prop=pageimages|extracts&piprop=thumbnail|name&pithumbsize=960"
            + "&exintro=1&explaintext=1&exchars=1100&format=json&redirects=1";

        string json = await GetStringPoliteAsync(url, ct);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("query", out var q)
            || !q.TryGetProperty("pages", out var pages)
            || pages.ValueKind != JsonValueKind.Object)
            return (null, "");

        // Sort by search index so best Wikipedia match comes first
        var ordered = pages.EnumerateObject()
            .Select(p => p.Value)
            .OrderBy(p => p.TryGetProperty("index", out var idx) ? idx.GetInt32() : 999)
            .ToList();

        string stateCheck = (expectedStateRegion ?? "").Trim();
        string bestExtract = "";
        foreach (var page in ordered)
        {
            string title = page.TryGetProperty("title", out var t) ? (t.GetString() ?? "") : "";
            string extract = page.TryGetProperty("extract", out var ex) ? (ex.GetString() ?? "") : "";
            string combinedText = $"{title} {extract}";
            if (!string.IsNullOrWhiteSpace(stateCheck)
                && !stateCheck.Equals("USA", StringComparison.OrdinalIgnoreCase)
                && !combinedText.Contains(stateCheck, StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"  [GeoGuard] Skipping Wikipedia hit '{title}' (does not mention '{stateCheck}')");
                continue;
            }

            if (string.IsNullOrWhiteSpace(bestExtract) && !string.IsNullOrWhiteSpace(extract))
                bestExtract = extract;

            if (!page.TryGetProperty("thumbnail", out var thumb)
                || !thumb.TryGetProperty("source", out var srcEl))
                continue;

            string imgUrl = srcEl.GetString() ?? "";
            string pageImage = page.TryGetProperty("pageimage", out var pi) ? (pi.GetString() ?? title) : title;
            if (string.IsNullOrWhiteSpace(imgUrl)) continue;
            if (imgUrl.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
                || imgUrl.Contains(".svg.png", StringComparison.OrdinalIgnoreCase)
                || BadTitleRegex.IsMatch(pageImage))
                continue;

            // Fetch license/description from Commons imageinfo for this Wikipedia lead file
            var (license, attrib, desc) = await TryFetchCommonsMetaAsync($"File:{pageImage}", ct);
            string mime = imgUrl.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
            return (new RawCandidate(
                Source: "wikipedia_commons_lead",
                PageTitle: $"File:{pageImage}",
                ImageUrl: imgUrl,
                Mime: mime,
                License: string.IsNullOrWhiteSpace(license) ? "Wikimedia Commons (CC / Public Domain)" : license,
                Attribution: attrib,
                Description: string.IsNullOrWhiteSpace(desc) ? $"Wikipedia lead image for {title}" : desc,
                WikiExtract: extract), extract);
        }

        return (null, bestExtract);
    }

    private async Task<List<RawCandidate>> SearchCommonsBitmapsAsync(string query, CancellationToken ct)
    {
        string search = $"filetype:bitmap {query}";
        string url = "https://commons.wikimedia.org/w/api.php?action=query&generator=search&gsrnamespace=6&gsrlimit=8"
            + $"&gsrsearch={Uri.EscapeDataString(search)}"
            + "&prop=imageinfo&iiprop=url|mime|size|extmetadata&iiurlwidth=960&format=json";

        string json = await GetStringPoliteAsync(url, ct);
        using var doc = JsonDocument.Parse(json);
        var list = new List<RawCandidate>();
        if (!doc.RootElement.TryGetProperty("query", out var q)
            || !q.TryGetProperty("pages", out var pages)
            || pages.ValueKind != JsonValueKind.Object)
            return list;

        var ordered = pages.EnumerateObject()
            .Select(p => p.Value)
            .OrderBy(p => p.TryGetProperty("index", out var idx) ? idx.GetInt32() : 999);

        foreach (var page in ordered)
        {
            string title = page.TryGetProperty("title", out var t) ? (t.GetString() ?? "") : "";
            if (BadTitleRegex.IsMatch(title)) continue;
            if (!page.TryGetProperty("imageinfo", out var infoArr) || infoArr.GetArrayLength() == 0) continue;

            var ii = infoArr[0];
            string mime = ii.TryGetProperty("mime", out var m) ? (m.GetString() ?? "") : "";
            if (!mime.Contains("jpeg", StringComparison.OrdinalIgnoreCase) && !mime.Contains("png", StringComparison.OrdinalIgnoreCase))
                continue;

            string imgUrl = ii.TryGetProperty("thumburl", out var tu) && !string.IsNullOrWhiteSpace(tu.GetString())
                ? tu.GetString()!
                : (ii.TryGetProperty("url", out var u) ? (u.GetString() ?? "") : "");
            if (string.IsNullOrWhiteSpace(imgUrl)) continue;

            var (license, attrib, desc) = ParseExtMetadata(ii);
            if (BadTitleRegex.IsMatch(desc)) continue;

            list.Add(new RawCandidate(
                Source: "wikimedia_commons",
                PageTitle: title,
                ImageUrl: imgUrl,
                Mime: mime,
                License: string.IsNullOrWhiteSpace(license) ? "Wikimedia Commons" : license,
                Attribution: attrib,
                Description: desc,
                WikiExtract: ""));
        }
        return list;
    }

    private async Task<(string License, string Attribution, string Description)> TryFetchCommonsMetaAsync(
        string fileTitle,
        CancellationToken ct)
    {
        try
        {
            string url = "https://commons.wikimedia.org/w/api.php?action=query"
                + $"&titles={Uri.EscapeDataString(fileTitle)}"
                + "&prop=imageinfo&iiprop=extmetadata&format=json";
            string json = await GetStringPoliteAsync(url, ct);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("query", out var q)
                || !q.TryGetProperty("pages", out var pages))
                return ("", "", "");

            foreach (var p in pages.EnumerateObject())
            {
                if (p.Value.TryGetProperty("imageinfo", out var arr) && arr.GetArrayLength() > 0)
                    return ParseExtMetadata(arr[0]);
            }
        }
        catch
        {
            // Non-fatal metadata enrichment miss
        }
        return ("", "", "");
    }

    private static (string License, string Attribution, string Description) ParseExtMetadata(JsonElement ii)
    {
        if (!ii.TryGetProperty("extmetadata", out var em) || em.ValueKind != JsonValueKind.Object)
            return ("", "", "");

        string GetMeta(string key)
        {
            if (!em.TryGetProperty(key, out var prop) || !prop.TryGetProperty("value", out var val)) return "";
            string s = HtmlTagRegex.Replace(val.GetString() ?? "", " ");
            s = WebUtility.HtmlDecode(s);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s.Length > 360 ? s[..360] : s;
        }

        return (GetMeta("LicenseShortName"), GetMeta("Artist"), GetMeta("ImageDescription"));
    }

    private async Task<string> GetStringPoliteAsync(string url, CancellationToken ct)
    {
        byte[] data = await GetBytesPoliteAsync(url, ct);
        return System.Text.Encoding.UTF8.GetString(data);
    }

    private async Task<byte[]> GetBytesPoliteAsync(string url, CancellationToken ct)
    {
        for (int attempt = 1; attempt <= 4; attempt++)
        {
            await _rateLock.WaitAsync(ct);
            try
            {
                var elapsed = DateTime.UtcNow - _lastRequestUtc;
                if (elapsed < MinDelay)
                    await Task.Delay(MinDelay - elapsed, ct);
                _lastRequestUtc = DateTime.UtcNow;
            }
            finally
            {
                _rateLock.Release();
            }

            using var resp = await _http.GetAsync(url, ct);
            if (resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode == 503)
            {
                int waitSec = resp.Headers.RetryAfter?.Delta is TimeSpan d ? (int)Math.Ceiling(d.TotalSeconds) : attempt * 4;
                waitSec = Math.Clamp(waitSec, 2, 20);
                Console.WriteLine($"  [RateLimit] Wikimedia HTTP {(int)resp.StatusCode}; backing off {waitSec}s (attempt {attempt}/4)...");
                await Task.Delay(TimeSpan.FromSeconds(waitSec), ct);
                continue;
            }
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsByteArrayAsync(ct);
        }
        throw new InvalidOperationException($"Wikimedia request failed after 4 retries: {url}");
    }

    public void Dispose()
    {
        _http.Dispose();
        _rateLock.Dispose();
    }
}
