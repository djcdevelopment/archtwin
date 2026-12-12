using System.Buffers.Binary;
using System.IO.Compression;
using StbImageSharp;

namespace ArchTwin.Vision;

/// <summary>
/// Decodes downloaded JPEG/PNG photos in pure managed C#, detects B&W archival scans,
/// extracts perceptual HSV/RGB telemetry for facade (wall) and upper (roof) bands,
/// and writes cropped PNGs for region-focused CLIP ViT-L-14 scoring.
/// </summary>
public static class ImageRegionAnalyzer
{
    public static (double MeanSaturation, bool IsGrayscale, int Width, int Height) InspectColorfulness(string imagePath)
    {
        using var fs = File.OpenRead(imagePath);
        var img = ImageResult.FromStream(fs, ColorComponents.RedGreenBlue);
        int w = img.Width;
        int h = img.Height;
        byte[] rgb = img.Data;

        int step = Math.Max(1, (int)Math.Sqrt((w * h) / 4000.0));
        double satSum = 0.0;
        int count = 0;

        for (int y = 0; y < h; y += step)
        {
            for (int x = 0; x < w; x += step)
            {
                int i = (y * w + x) * 3;
                RgbToHsv(rgb[i], rgb[i + 1], rgb[i + 2], out _, out double s, out _);
                satSum += s;
                count++;
            }
        }

        double meanSat = count > 0 ? satSum / count : 0.0;
        return (Math.Round(meanSat, 4), meanSat < 0.055, w, h);
    }

    public static RegionColorSummary AnalyzeAndCrop(string imagePath, string cacheDir)
    {
        Directory.CreateDirectory(cacheDir);
        using var fs = File.OpenRead(imagePath);
        var img = ImageResult.FromStream(fs, ColorComponents.RedGreenBlue);
        int w = img.Width;
        int h = img.Height;
        byte[] rgb = img.Data;

        // Overall colorfulness check
        var (meanSat, isGray, _, _) = ComputeOverallStats(rgb, w, h);

        // Roof band: upper-middle center (y: 22%..58%, x: 22%..84%), filtering out blue sky and blown-out clouds
        int rx0 = (int)(w * 0.22);
        int rx1 = Math.Max(rx0 + 16, (int)(w * 0.84));
        int ry0 = (int)(h * 0.22);
        int ry1 = Math.Max(ry0 + 16, (int)(h * 0.58));
        var roofBand = AnalyzeBand("roof_band", rgb, w, h, rx0, ry0, rx1, ry1, excludeSky: true, excludeFoliage: false);

        // Wall/facade band: central building core (y: 44%..74%, x: 24%..80%), filtering sky, foliage, and dark foreground ground
        int wx0 = (int)(w * 0.24);
        int wx1 = Math.Max(wx0 + 16, (int)(w * 0.80));
        int wy0 = (int)(h * 0.44);
        int wy1 = Math.Max(wy0 + 16, (int)(h * 0.74));
        var wallBand = AnalyzeBand("wall_band", rgb, w, h, wx0, wy0, wx1, wy1, excludeSky: true, excludeFoliage: true);

        string roofCropPath = Path.Combine(cacheDir, "crop_roof.png");
        string wallCropPath = Path.Combine(cacheDir, "crop_wall.png");
        WriteCropPng(rgb, w, h, rx0, ry0, rx1, ry1, roofCropPath);
        WriteCropPng(rgb, w, h, wx0, wy0, wx1, wy1, wallCropPath);

        return new RegionColorSummary(
            Width: w,
            Height: h,
            OverallMeanSaturation: Math.Round(meanSat, 4),
            IsLikelyGrayscale: isGray,
            WallBand: wallBand,
            RoofBand: roofBand,
            WallCropPath: wallCropPath,
            RoofCropPath: roofCropPath);
    }

    private static (double MeanSat, bool IsGray, int W, int H) ComputeOverallStats(byte[] rgb, int w, int h)
    {
        int step = Math.Max(1, (int)Math.Sqrt((w * h) / 4000.0));
        double satSum = 0.0;
        int n = 0;
        for (int y = 0; y < h; y += step)
        {
            for (int x = 0; x < w; x += step)
            {
                int i = (y * w + x) * 3;
                RgbToHsv(rgb[i], rgb[i + 1], rgb[i + 2], out _, out double s, out _);
                satSum += s;
                n++;
            }
        }
        double meanSat = n > 0 ? satSum / n : 0.0;
        return (meanSat, meanSat < 0.055, w, h);
    }

    private static BandColorStats AnalyzeBand(
        string regionName,
        byte[] rgb,
        int w,
        int h,
        int x0,
        int y0,
        int x1,
        int y1,
        bool excludeSky,
        bool excludeFoliage)
    {
        int step = Math.Max(1, (int)Math.Sqrt(((x1 - x0) * (y1 - y0)) / 3500.0));
        int sampled = 0;
        double sumL = 0, sumS = 0, sumR = 0, sumG = 0, sumB = 0;
        int cWhite = 0, cRedBrick = 0, cGreenTeal = 0, cDark = 0, cWarmTan = 0, cCoolGray = 0;

        for (int y = y0; y < y1; y += step)
        {
            for (int x = x0; x < x1; x += step)
            {
                int i = (y * w + x) * 3;
                byte r = rgb[i], g = rgb[i + 1], b = rgb[i + 2];
                RgbToHsv(r, g, b, out double hue, out double sat, out double val);

                // Filter out blue sky pixels
                if (excludeSky && hue >= 188.0 && hue <= 248.0 && sat >= 0.16 && val >= 0.42)
                    continue;
                // Filter out bright overcast sky only in very top edge of roof band
                if (excludeSky && y < h * 0.22 && sat < 0.08 && val > 0.92)
                    continue;
                // Filter out dark tree/grass foliage and deep foreground shadow in wall band
                if (excludeFoliage && hue >= 62.0 && hue <= 158.0 && sat >= 0.22 && val < 0.58)
                    continue;
                if (excludeFoliage && val < 0.20)
                    continue;

                sampled++;
                double lum = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0;
                sumL += lum;
                sumS += sat;
                sumR += r;
                sumG += g;
                sumB += b;

                if (val >= 0.68 && sat <= 0.18)
                {
                    cWhite++;
                }
                else if (val <= 0.30 && sat <= 0.30)
                {
                    cDark++;
                }
                else if ((hue <= 28.0 || hue >= 342.0) && sat >= 0.22 && val >= 0.22 && val <= 0.82)
                {
                    cRedBrick++;
                }
                else if (hue >= 105.0 && hue <= 185.0 && sat >= 0.18 && val >= 0.18)
                {
                    cGreenTeal++;
                }
                else if (hue > 24.0 && hue <= 55.0 && sat >= 0.12 && val >= 0.45)
                {
                    cWarmTan++;
                }
                else if (sat < 0.18 && val > 0.30 && val < 0.76)
                {
                    cCoolGray++;
                }
            }
        }

        if (sampled == 0)
        {
            return new BandColorStats(regionName, 0, 0, 0, 0, 0, 0, 0, 0, 0, "unknown", "#808080");
        }

        double d = sampled;
        var buckets = new (string Name, double Ratio)[]
        {
            ("white_bright", cWhite / d),
            ("red_brick_terracotta", cRedBrick / d),
            ("green_teal_patina", cGreenTeal / d),
            ("dark_slate_iron", cDark / d),
            ("warm_tan_adobe_buff", cWarmTan / d),
            ("cool_gray_stone_concrete", cCoolGray / d),
        };
        string dominant = buckets.OrderByDescending(b => b.Ratio).First().Name;
        int mr = Math.Clamp((int)Math.Round(sumR / d), 0, 255);
        int mg = Math.Clamp((int)Math.Round(sumG / d), 0, 255);
        int mb = Math.Clamp((int)Math.Round(sumB / d), 0, 255);

        return new BandColorStats(
            RegionName: regionName,
            SampledPixels: sampled,
            MeanLuminance: Math.Round(sumL / d, 3),
            MeanSaturation: Math.Round(sumS / d, 3),
            WhiteRatio: Math.Round(cWhite / d, 3),
            RedBrownBrickRatio: Math.Round(cRedBrick / d, 3),
            GreenTealRatio: Math.Round(cGreenTeal / d, 3),
            DarkNeutralRatio: Math.Round(cDark / d, 3),
            WarmTanAdobeRatio: Math.Round(cWarmTan / d, 3),
            CoolGrayRatio: Math.Round(cCoolGray / d, 3),
            DominantHueBucket: dominant,
            MeanHex: $"#{mr:X2}{mg:X2}{mb:X2}");
    }

    private static void RgbToHsv(byte rb, byte gb, byte bb, out double h, out double s, out double v)
    {
        double r = rb / 255.0;
        double g = gb / 255.0;
        double b = bb / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        v = max;
        s = max <= 1e-6 ? 0.0 : delta / max;
        if (delta <= 1e-6)
        {
            h = 0.0;
        }
        else if (Math.Abs(max - r) < 1e-9)
        {
            h = 60.0 * (((g - b) / delta) % 6.0);
            if (h < 0) h += 360.0;
        }
        else if (Math.Abs(max - g) < 1e-9)
        {
            h = 60.0 * (((b - r) / delta) + 2.0);
        }
        else
        {
            h = 60.0 * (((r - g) / delta) + 4.0);
        }
    }

    /// <summary>
    /// Minimal pure-C# RGB PNG writer (RFC 2083) using ZLibStream — zero native image library dependencies.
    /// </summary>
    private static void WriteCropPng(byte[] srcRgb, int srcW, int srcH, int x0, int y0, int x1, int y1, string outPath)
    {
        int cw = Math.Clamp(x1 - x0, 1, srcW - x0);
        int ch = Math.Clamp(y1 - y0, 1, srcH - y0);

        byte[] raw = new byte[ch * (1 + cw * 3)];
        for (int y = 0; y < ch; y++)
        {
            int dstRow = y * (1 + cw * 3);
            raw[dstRow] = 0; // filter None
            int srcOffset = ((y0 + y) * srcW + x0) * 3;
            Buffer.BlockCopy(srcRgb, srcOffset, raw, dstRow + 1, cw * 3);
        }

        byte[] compressed;
        using (var ms = new MemoryStream())
        {
            using (var zs = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                zs.Write(raw, 0, raw.Length);
            compressed = ms.ToArray();
        }

        using var outMs = new MemoryStream();
        outMs.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), cw);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), ch);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 2; // RGB
        WriteChunk(outMs, "IHDR"u8, ihdr);
        WriteChunk(outMs, "IDAT"u8, compressed);
        WriteChunk(outMs, "IEND"u8, []);
        File.WriteAllBytes(outPath, outMs.ToArray());
    }

    private static void WriteChunk(Stream s, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> lenBuf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBuf, data.Length);
        s.Write(lenBuf);
        s.Write(type);
        s.Write(data);

        uint crc = Crc32(type, data);
        Span<byte> crcBuf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBuf, crc);
        s.Write(crcBuf);
    }

    private static uint Crc32(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        uint crc = 0xFFFFFFFFu;
        crc = UpdateCrc(crc, a);
        crc = UpdateCrc(crc, b);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte bt in data)
        {
            crc ^= bt;
            for (int k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return crc;
    }
}
