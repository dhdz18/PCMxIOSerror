using System.Windows;
using System.Windows.Input;
using IPhoneMirror.App.Services;
using IPhoneView.Touch;
using TouchPoint = IPhoneMirror.App.Services.TouchPoint;

namespace IPhoneView;

// Emulator-style controls for shooters: the mouse turns the camera without
// holding a button, WASD drives the on-screen joystick, the left button fires.
public partial class MainWindow
{
    private const int LookFinger = 0, MoveFinger = 1, FireFinger = 2, FirstKeyFinger = 3;

    private readonly HashSet<Key> _moveKeys = new();
    private (double U, double V) _look;
    private bool _lookDown, _moveDown, _fireDown;
    private double _sensitivity = 1.0;

    private (double U, double V) Spot(string name, double u, double v) =>
        _bindings.Find(name, Landscape) is { } point ? (point.U, point.V) : (u, v);

    private double MoveRadius => _bindings.Find("MoveSize", Landscape)?.U ?? 0.09;

    private void ResizeJoystick(double step)
    {
        var radius = Math.Round(Math.Clamp(MoveRadius + step, 0.02, 0.30), 2);
        var saved = _bindings.Set(new KeyPoint("MoveSize", Landscape, radius, 0));
        UpdateJoystick();
        UpdateMoveRing();
        TouchStatus.Text = saved ? $"Độ rộng joystick: {radius * 100:F0}" : "Không lưu được file phím.";
    }

    private TouchPoint At(int finger, string action, double u, double v)
    {
        var p = TouchMapper.Map(u * _videoSize.Width, v * _videoSize.Height,
            _videoSize.Width, _videoSize.Height, _videoSize.Width, _videoSize.Height,
            _orientation, _rotation, clamp: true)!.Value;
        return new TouchPoint(finger, action, p.X, p.Y);
    }

    private void Aim_Click(object sender, RoutedEventArgs e) => ToggleAim();

    private void ToggleAim()
    {
        if (Preview.Locked) { StopAim(); return; }
        if (_mapping || _bridge is not { IsReady: true } || _videoSize.Width == 0)
        {
            TouchStatus.Text = "Hãy bật cảm ứng và thoát gán phím trước.";
            return;
        }
        ReleaseKeys();
        if (_fingerDown) return;
        Preview.Lock();
        if (Preview.Locked) TouchStatus.Text = $"Chế độ ngắm. F1/Esc: thoát, F6/F7: độ nhạy ({_sensitivity:F1}).";
    }

    private void StopAim()
    {
        ReleaseAimFingers();
        Preview.Unlock();
        TouchStatus.Text = "Đã thoát chế độ ngắm.";
    }

    private void ReleaseAimFingers()
    {
        if (_lookDown) Enqueue(At(LookFinger, "up", _look.U, _look.V));
        _lookDown = false;
        Fire(false);
        HandleMappedKeyUp(Key.F3);
        _moveKeys.Clear();
        UpdateJoystick();
    }

    private void Preview_Look(int dx, int dy)
    {
        if (_bridge is not { IsReady: true } || _videoSize.Width == 0) return;
        var anchor = Spot("Look", 0.70, 0.45);
        if (!_lookDown)
        {
            _look = anchor;
            _lookDown = true;
            Enqueue(At(LookFinger, "down", _look.U, _look.V));
        }
        var u = _look.U + dx * _sensitivity / 1000;
        var v = _look.V + dy * _sensitivity / 1000 * _videoSize.Width / _videoSize.Height;
        // Lift and start again at the anchor before the finger leaves the look area.
        if (Math.Abs(u - anchor.U) > 0.2 || Math.Abs(v - anchor.V) > 0.3)
        {
            Enqueue(At(LookFinger, "up", _look.U, _look.V));
            _lookDown = false;
            return;
        }
        _look = (u, v);
        Enqueue(At(LookFinger, "move", u, v));
    }

    private void Preview_Button(bool right, bool pressed)
    {
        if (!right) { Fire(pressed); return; }
        // The right button acts as a normal key bound with F3 (scope).
        if (pressed) HoldPoint(Key.F3, "Scope");
        else HandleMappedKeyUp(Key.F3);
    }

    private void Fire(bool pressed)
    {
        if (pressed == _fireDown || (pressed && _bridge is not { IsReady: true })) return;
        _fireDown = pressed;
        var (u, v) = Spot("Fire", 0.88, 0.72);
        Enqueue(At(FireFinger, pressed ? "down" : "up", u, v));
    }

    private static bool IsMoveKey(Key key) => key is Key.W or Key.A or Key.S or Key.D;

    private void UpdateJoystick()
    {
        var x = (_moveKeys.Contains(Key.D) ? 1 : 0) - (_moveKeys.Contains(Key.A) ? 1 : 0);
        var y = (_moveKeys.Contains(Key.S) ? 1 : 0) - (_moveKeys.Contains(Key.W) ? 1 : 0);
        var (u, v) = Spot("Move", 0.17, 0.70);
        if (x == 0 && y == 0)
        {
            if (_moveDown) Enqueue(At(MoveFinger, "up", u, v));
            _moveDown = false;
            return;
        }
        if (_videoSize.Width == 0) return;
        // Radius is a share of the picture height, adjusted with F8/F9.
        var radius = MoveRadius / Math.Sqrt(x * x + y * y);
        if (!_moveDown)
        {
            _moveDown = true;
            Enqueue(At(MoveFinger, "down", u, v));
        }
        Enqueue(At(MoveFinger, "move",
            u + x * radius * _videoSize.Height / _videoSize.Width, v + y * radius));
    }
}
