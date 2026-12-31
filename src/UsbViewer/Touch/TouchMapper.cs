namespace IPhoneView.Touch;

internal enum RotationMode { Auto, Flipped, Off }

// Converts a point in the preview window to the phone's portrait touch surface.
internal static class TouchMapper
{
    // Returns null on the black bars unless clamp is set (used while dragging,
    // so a swipe that leaves the picture still ends on its edge).
    internal static (double X, double Y)? Map(double x, double y, double width, double height,
        uint videoWidth, uint videoHeight, int? orientation, RotationMode mode, bool clamp)
    {
        if (width <= 0 || height <= 0 || videoWidth == 0 || videoHeight == 0) return null;
        var scale = Math.Min(width / videoWidth, height / videoHeight);
        double contentWidth = videoWidth * scale, contentHeight = videoHeight * scale;
        var u = (x - (width - contentWidth) / 2) / contentWidth;
        var v = (y - (height - contentHeight) / 2) / contentHeight;
        if (!clamp && (u < 0 || u > 1 || v < 0 || v > 1)) return null;
        u = Math.Clamp(u, 0, 1);
        v = Math.Clamp(v, 0, 1);
        if (mode == RotationMode.Off) return (u, v);

        // SpringBoard: 1 portrait, 2 upside down, 3 landscape, 4 landscape (home left).
        // The video shape wins when the reported value disagrees with it.
        var turn = videoWidth > videoHeight
            ? (orientation == 4 ? 4 : 3)
            : (orientation == 2 ? 2 : 1);
        if (mode == RotationMode.Flipped) turn = turn switch { 1 => 2, 2 => 1, 3 => 4, _ => 3 };
        return turn switch
        {
            2 => (1 - u, 1 - v),
            3 => (1 - v, u),
            4 => (v, 1 - u),
            _ => (u, v),
        };
    }
}
