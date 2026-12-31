using System.IO;
using System.Windows;
using System.Windows.Input;
using IPhoneMirror.App.Services;
using IPhoneView.Touch;
using TouchPoint = IPhoneMirror.App.Services.TouchPoint;

namespace IPhoneView;

// Key mapping: holding a key holds a finger at the point bound to it.
public partial class MainWindow
{
    private readonly KeyBindings _bindings = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCMxIOS", "keys.json"));
    private readonly Dictionary<Key, TouchPoint> _held = new();
    private bool _mapping;
    private (double U, double V)? _picked;

    private bool Landscape => _videoSize.Width > _videoSize.Height;

    private void Map_Click(object sender, RoutedEventArgs e)
    {
        if (Preview.Locked) StopAim();
        ReleaseKeys();
        _mapping = !_mapping;
        _picked = null;
        MapButton.Content = _mapping ? "Xong gán phím" : "Gán phím";
        ShowMappingStatus(_mapping ? "Bấm vào nút trong game rồi nhấn phím. F2: nút bắn, F3: ống ngắm, F4: tâm joystick, F5: vùng xoay camera." : "Đã thoát gán phím.");
    }

    private void ClearKeys_Click(object sender, RoutedEventArgs e)
    {
        ReleaseKeys();
        var saved = _bindings.Clear(Landscape);
        ShowMappingStatus(saved ? "Đã xóa phím của hướng màn hình này." : "Không lưu được file phím.");
    }

    private void ShowMappingStatus(string message)
    {
        var keys = _bindings.Keys(Landscape);
        var list = keys.Length == 0 ? "chưa có" : string.Join(", ", keys);
        TouchStatus.Text = $"{message} Phím đã gán ({(Landscape ? "ngang" : "dọc")}): {list}";
    }

    // In mapping mode a click picks a point instead of touching the phone.
    private void PickPoint(string action, double x, double y, double width, double height)
    {
        if (action != "down") return;
        _picked = TouchMapper.Map(x, y, width, height, _videoSize.Width, _videoSize.Height,
            null, RotationMode.Off, clamp: false);
        if (_picked is not null) ShowMappingStatus("Nhấn phím muốn gán cho chỗ vừa bấm.");
    }

    // Returns true when the key was used, so it does not also press a button.
    private bool HandleMappedKeyDown(Key key, bool repeat)
    {
        if (key is Key.F11 or Key.Escape or Key.LWin or Key.RWin || _videoSize.Width == 0) return false;
        if (Preview.Locked && IsMoveKey(key))
        {
            if (_moveKeys.Add(key)) UpdateJoystick();
            return true;
        }
        var name = key switch
        {
            Key.F2 => "Fire", Key.F3 => "Scope", Key.F4 => "Move", Key.F5 => "Look",
            _ => key.ToString()
        };
        if (_mapping)
        {
            if (repeat || _picked is not { } point) return true;
            _picked = null;
            var saved = _bindings.Set(new KeyPoint(name, Landscape, point.U, point.V));
            ShowMappingStatus(saved ? $"Đã gán {name}. Bấm chỗ tiếp theo." : "Không lưu được file phím.");
            return true;
        }

        if (_held.ContainsKey(key)) return true;
        if (_bindings.Find(name, Landscape) is null) return false;
        if (!repeat) HoldPoint(key, name);
        return true;
    }

    private void HoldPoint(Key key, string name)
    {
        if (_held.ContainsKey(key) || _bridge is not { IsReady: true } ||
            _videoSize.Width == 0 || _bindings.Find(name, Landscape) is not { } binding) return;
        var finger = Enumerable.Range(FirstKeyFinger, CoreDeviceTouchProtocol.MaxSlots - FirstKeyFinger)
            .FirstOrDefault(id => _held.Values.All(held => held.PointerId != id));
        if (finger == 0) return;
        var touch = At(finger, "down", binding.U, binding.V);
        _held[key] = touch;
        Enqueue(touch);
    }

    private bool HandleMappedKeyUp(Key key)
    {
        if (_moveKeys.Remove(key))
        {
            UpdateJoystick();
            return true;
        }
        if (!_held.Remove(key, out var touch)) return false;
        Enqueue(touch with { Action = "up" });
        return true;
    }

    private void ReleaseKeys()
    {
        foreach (var key in _held.Keys.ToArray()) HandleMappedKeyUp(key);
    }

    // Key-up events go elsewhere once the window loses focus.
    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (Preview.Locked) StopAim();
        ReleaseKeys();
    }

    private void Window_KeyUp(object sender, KeyEventArgs e)
    {
        if (HandleMappedKeyUp(ActualKey(e))) e.Handled = true;
    }

    private static Key ActualKey(KeyEventArgs e) => e.Key switch
    {
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.System => e.SystemKey,
        _ => e.Key
    };
}
