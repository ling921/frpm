using System.Text.Json;
using Avalonia;

namespace Frpm.Desktop;

internal sealed record SavedWindowState(
    int X,
    int Y,
    double Width,
    double Height,
    bool IsMaximized);

internal sealed record ResolvedWindowPlacement(
    PixelPoint? Position,
    double Width,
    double Height,
    bool IsMaximized,
    bool UseCenterScreen);

internal static class DesktopWindowStateStore
{
    private const string FileName = "window-state.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static SavedWindowState? Load(string dataDirectory)
    {
        try
        {
            var path = Path.Combine(dataDirectory, FileName);
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path);
            var state = JsonSerializer.Deserialize<SavedWindowState>(json);
            if (state is null || !IsValidDimension(state.Width) || !IsValidDimension(state.Height))
            {
                return null;
            }
            return state;
        }
        catch
        {
            return null;
        }
    }

    public static void Save(string dataDirectory, SavedWindowState state)
    {
        if (!IsValidDimension(state.Width) || !IsValidDimension(state.Height)) return;
        try
        {
            Directory.CreateDirectory(dataDirectory);
            var path = Path.Combine(dataDirectory, FileName);
            var tempPath = $"{path}.{Environment.ProcessId}.tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(state, JsonOptions));
            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            // Window state persistence is best-effort and must never crash startup or shutdown.
        }
    }

    /// <summary>
    /// Validates a saved window state against the currently attached monitors' working areas.
    /// Guarantees the window fits within the target screen and its titlebar remains reachable;
    /// if the saved monitor was unplugged or coordinates are off-screen, falls back to CenterScreen.
    /// </summary>
    public static ResolvedWindowPlacement? ResolvePlacement(
        SavedWindowState saved,
        IReadOnlyList<PixelRect> workingAreas,
        double minWidth,
        double minHeight,
        double scaling)
    {
        if (!IsValidDimension(saved.Width) || !IsValidDimension(saved.Height)) return null;

        var safeScale = scaling is > 0.25 and <= 8.0 ? scaling : 1.0;

        // Headless or Wayland environments may not expose screen working areas.
        if (workingAreas.Count == 0)
        {
            var fallbackW = Math.Clamp(saved.Width, minWidth, 3840);
            var fallbackH = Math.Clamp(saved.Height, minHeight, 2160);
            return new ResolvedWindowPlacement(null, fallbackW, fallbackH, saved.IsMaximized, UseCenterScreen: true);
        }

        var widthPx = (int)Math.Round(saved.Width * safeScale);
        var titlebarHeightPx = Math.Max(24, (int)Math.Round(38 * safeScale));
        var minVisibleWidthPx = Math.Max(80, (int)Math.Round(120 * safeScale));
        var minVisibleHeightPx = Math.Max(20, (int)Math.Round(28 * safeScale));

        var savedTitlebar = new PixelRect(saved.X, saved.Y, Math.Max(widthPx, minVisibleWidthPx), titlebarHeightPx);

        PixelRect? matchedArea = null;
        long bestIntersectionArea = 0;

        foreach (var area in workingAreas)
        {
            if (area.Width <= 0 || area.Height <= 0) continue;
            var intersect = savedTitlebar.Intersect(area);
            if (intersect.Width >= minVisibleWidthPx && intersect.Height >= minVisibleHeightPx)
            {
                var pxArea = (long)intersect.Width * intersect.Height;
                if (pxArea > bestIntersectionArea)
                {
                    bestIntersectionArea = pxArea;
                    matchedArea = area;
                }
            }
        }

        if (matchedArea is null)
        {
            var primary = workingAreas[0];
            var maxW = Math.Max(minWidth, primary.Width / safeScale);
            var maxH = Math.Max(minHeight, primary.Height / safeScale);
            var clampedW = Math.Clamp(saved.Width, minWidth, maxW);
            var clampedH = Math.Clamp(saved.Height, minHeight, maxH);
            return new ResolvedWindowPlacement(null, clampedW, clampedH, saved.IsMaximized, UseCenterScreen: true);
        }

        var target = matchedArea.Value;
        var targetMaxW = Math.Max(minWidth, target.Width / safeScale);
        var targetMaxH = Math.Max(minHeight, target.Height / safeScale);
        var finalW = Math.Clamp(saved.Width, minWidth, targetMaxW);
        var finalH = Math.Clamp(saved.Height, minHeight, targetMaxH);
        var finalWPx = (int)Math.Round(finalW * safeScale);

        var minX = target.X - finalWPx + minVisibleWidthPx;
        var maxX = target.Right - minVisibleWidthPx;
        var clampedX = minX <= maxX ? Math.Clamp(saved.X, minX, maxX) : target.X;

        var minY = target.Y;
        var maxY = Math.Max(target.Y, target.Bottom - titlebarHeightPx);
        var clampedY = Math.Clamp(saved.Y, minY, maxY);

        return new ResolvedWindowPlacement(
            new PixelPoint(clampedX, clampedY),
            finalW,
            finalH,
            saved.IsMaximized,
            UseCenterScreen: false);
    }

    private static bool IsValidDimension(double value) =>
        !double.IsNaN(value) && !double.IsInfinity(value) && value >= 200 && value <= 16384;
}
