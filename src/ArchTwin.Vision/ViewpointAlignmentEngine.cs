namespace ArchTwin.Vision;

public sealed record CameraSpec(string Label, string ViewMode, bool IsOrtho, double YawRad, double PitchRad, double Zoom);

public static class ViewpointAlignmentEngine
{
    public static CameraSpec ResolveCamera(string viewpoint, string pitchHint, double widthM, double depthM, double heightM)
    {
        var vp = (viewpoint ?? string.Empty).Trim().ToLowerInvariant();
        var ph = (pitchHint ?? string.Empty).Trim().ToLowerInvariant();
        double w = SanitizeDimension(widthM);
        double d = SanitizeDimension(depthM);
        double h = SanitizeDimension(heightM);
        double zoom = ComputeZoom(w, d, h);

        return vp switch
        {
            "front_elevation" or "front" => new CameraSpec(
                "front_elevation", "front", true, 0.0, 0.0,
                Clamp(0.85 + (w / Math.Max(d, 1.0)) * 0.25, 0.85, 1.35)),

            "oblique_3q_left" => new CameraSpec(
                "oblique_3q_left", "iso", false, -0.62,
                ph == "elevated" ? 0.48 : 0.24, zoom),

            "oblique_3q_right" => new CameraSpec(
                "oblique_3q_right", "iso", false, 0.62,
                ph == "elevated" ? 0.48 : 0.24, zoom),

            "side_elevation" or "side" => new CameraSpec(
                "side_elevation", "side", true, Math.PI / 2.0, 0.0, zoom),

            "aerial_plan" or "plan" or "top" => new CameraSpec(
                "aerial_plan", "plan", true, 0.0, 1.50, zoom),

            "4_quad" or "4-quad" or "habs_sheet" => new CameraSpec(
                "4_quad", "4-quad", true, 0.62, 0.44, zoom),

            _ => new CameraSpec(
                "default_iso", "iso", false, 0.62, 0.36,
                Clamp(zoom, 0.5, 1.40))
        };
    }

    public static IReadOnlyList<CameraSpec> BuildAblationSchedule(string viewpoint, string pitchHint, double widthM, double depthM, double heightM)
    {
        var matched = ResolveCamera(viewpoint, pitchHint, widthM, depthM, heightM);
        double w = SanitizeDimension(widthM);
        double d = SanitizeDimension(depthM);
        double h = SanitizeDimension(heightM);
        double zoom = ComputeZoom(w, d, h);

        return
        [
            matched,
            new CameraSpec("default_iso", "iso", false, 0.62, 0.44, zoom),
            new CameraSpec("front_ortho", "front", true, 0.0, 0.0,
                Clamp(0.85 + (w / Math.Max(d, 1.0)) * 0.25, 0.85, 1.35)),
            new CameraSpec("four_quad", "4-quad", true, 0.62, 0.44, zoom)
        ];
    }

    private static double SanitizeDimension(double value) =>
        double.IsFinite(value) && value > 0.0 ? value : 2.0;

    private static double ComputeZoom(double w, double d, double h)
    {
        double maxFootprint = Math.Max(w, d);
        if (h > maxFootprint * 1.4)
        {
            return Clamp(0.78 + (maxFootprint / h) * 0.17, 0.78, 0.95);
        }

        double aspect = w / Math.Max(d, 1.0);
        return Clamp(1.0 + (aspect - 1.0) * 0.09, 1.0, 1.18);
    }

    private static double Clamp(double value, double min, double max) =>
        Math.Min(Math.Max(value, min), max);
}
