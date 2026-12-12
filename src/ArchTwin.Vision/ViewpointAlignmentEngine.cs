namespace ArchTwin.Vision;

public sealed record CameraSpec(string Label, string ViewMode, bool IsOrtho, double YawRad, double PitchRad, double Zoom);

public static class ViewpointAlignmentEngine
{
    public static CameraSpec ResolveCamera(string viewpoint, string pitchHint, double widthM, double depthM, double heightM) =>
        new("stub", "iso", false, 0.62, 0.44, 1.0);

    public static IReadOnlyList<CameraSpec> BuildAblationSchedule(string viewpoint, string pitchHint, double widthM, double depthM, double heightM) =>
        [ResolveCamera(viewpoint, pitchHint, widthM, depthM, heightM)];
}
