using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace IPhoneView;

// A ring over the preview showing where the WASD joystick is, while mapping keys.
// A Popup is used because WPF cannot draw over the native video window.
public partial class MainWindow
{
    private Popup? _moveRing;

    private void UpdateMoveRing()
    {
        if (_moveRing is not null) _moveRing.IsOpen = false;
        if (!_mapping || _videoSize.Width == 0 || _bindings.Find("Move", Landscape) is not { } center) return;

        var scale = Math.Min(Preview.ActualWidth / _videoSize.Width, Preview.ActualHeight / _videoSize.Height);
        double width = _videoSize.Width * scale, height = _videoSize.Height * scale;
        var size = height * MoveRadius * 2;
        var ring = new Grid { Width = size, Height = size, IsHitTestVisible = false };
        ring.Children.Add(new Ellipse { Stroke = Brushes.Lime, StrokeThickness = 3 });
        ring.Children.Add(new TextBlock
        {
            Text = "WASD", Foreground = Brushes.Lime, FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        });
        _moveRing = new Popup
        {
            AllowsTransparency = true, PlacementTarget = Preview, Placement = PlacementMode.Relative,
            HorizontalOffset = (Preview.ActualWidth - width) / 2 + center.U * width - size / 2,
            VerticalOffset = (Preview.ActualHeight - height) / 2 + center.V * height - size / 2,
            Child = ring, IsOpen = true
        };
    }
}
