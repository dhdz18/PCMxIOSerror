using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IPhoneMirror.App.Services;
using IPhoneView.Touch;
using TouchPoint = IPhoneMirror.App.Services.TouchPoint;
namespace IPhoneView;

// Touch control over the same USB cable: mouse on the preview -> finger on the iPhone.
public partial class MainWindow
{
    private const int Finger = 0; // same slot as LookFinger; never used at the same time

    private DirectUsbInputBridge? _bridge;
    private CancellationTokenSource? _touchStart;
    private Task _touchStop = Task.CompletedTask;
    private UsbMuxResumeContext _muxResume = new();
    private string? _captureUdid;
    private (uint Width, uint Height) _videoSize;
    private int? _orientation;
    private RotationMode _rotation = RotationMode.Auto;

    // Touch frames are sent one at a time. Only the newest move is kept while a
    // frame is in flight, so the finger never lags behind the mouse.
    private readonly Queue<TouchPoint> _pending = new();
    private bool _sending;
    private bool _fingerDown;
    private bool _touchErrorShown;

    private void Touch_Click(object sender, RoutedEventArgs e)
    {
        if (_bridge is null) _ = StartTouchAsync();
        else _ = TurnTouchOffAsync();
    }

    private async Task TurnTouchOffAsync()
    {
        await StopTouchAsync();
        TouchStatus.Text = "Đã tắt cảm ứng.";
        UpdateTouchButtons();
    }

    private async Task StartTouchAsync()
    {
        if (_session == 0 || _captureUdid is not { } udid || _closing) return;
        await _touchStop;
        if (_session == 0 || _bridge is not null) return;

        var bridge = new DirectUsbInputBridge
        {
            ViewerInput = true,
            MuxResumeContext = _muxResume,
        };
        var start = new CancellationTokenSource();
        _bridge = bridge;
        _touchStart = start;
        _touchErrorShown = false;
        bridge.OnEvent += message => Dispatcher.BeginInvoke(() => OnBridgeEvent(bridge, message));
        TouchStatus.Text = "Đang khởi động cảm ứng… lần đầu có thể mất vài phút.";
        UpdateTouchButtons();
        try
        {
            await bridge.StartAsync(udid: udid, ct: start.Token);
            if (_bridge == bridge) TouchStatus.Text = "Cảm ứng đã bật. Bấm và kéo chuột trên màn hình iPhone.";
        }
        catch (Exception error)
        {
            if (_bridge != bridge) return;
            // Keep the more specific message from a bridge event, if one arrived.
            if (!_touchErrorShown)
                TouchStatus.Text = $"Không bật được cảm ứng: {error.Message}";
            await StopTouchAsync();
        }
        UpdateTouchButtons();
    }

    private Task StopTouchAsync()
    {
        var bridge = _bridge;
        if (bridge is null) return _touchStop;
        _bridge = null;
        _touchStart?.Cancel();
        _touchStart = null;
        _pending.Clear();
        _held.Clear();
        _moveKeys.Clear();
        _lookDown = _moveDown = _fireDown = false;
        Preview.Unlock();
        _fingerDown = false;
        _orientation = null;
        // Closing the bridge releases every contact on the phone.
        return _touchStop = bridge.StopAsync();
    }

    private void OnBridgeEvent(DirectUsbInputBridge source, BridgeEvent message)
    {
        if (source != _bridge) return;
        switch (message.Event)
        {
            case "screen_orientation":
                _orientation = message.ScreenOrientation;
                break;
            case "status" when !source.IsReady:
                TouchStatus.Text = $"Đang chuẩn bị cảm ứng… ({message.Code})";
                break;
            case "ready":
                TouchStatus.Text = "Cảm ứng đã bật.";
                break;
            case "error" or "user_action_required":
                _touchErrorShown = true;
                var hint = message.Code switch
                {
                    { } code when code.StartsWith("developer_mode", StringComparison.Ordinal) =>
                        "Bật Chế độ nhà phát triển: Cài đặt > Quyền riêng tư & Bảo mật.",
                    { } code when code.StartsWith("developer_image", StringComparison.Ordinal) =>
                        "Không chuẩn bị được Developer Disk Image. Kiểm tra internet và mở khóa iPhone.",
                    _ => "Mở khóa iPhone, kiểm tra cáp rồi bật lại.",
                };
                TouchStatus.Text = $"{hint} [{message.Code}] {message.Message}";
                break;
        }
        UpdateTouchButtons();
    }

    private void Preview_Pointer(string action, double x, double y, double width, double height)
    {
        if (action == "rightup")
        {
            HandleMappedKeyUp(Key.F3);
            return;
        }
        if (_mapping)
        {
            if (action == "rightdown")
            {
                BindMouse("Scope", "chuột phải", x, y, width, height);
                return;
            }
            PickPoint(action, x, y, width, height);
            return;
        }
        if (action == "rightdown")
        {
            HoldPoint(Key.F3, "Scope");
            return;
        }
        if (_bridge is not { IsReady: true })
        {
            _fingerDown = false;
            return;
        }
        if (action != "down" && !_fingerDown) return;
        var point = TouchMapper.Map(x, y, width, height, _videoSize.Width, _videoSize.Height,
            _orientation, _rotation, clamp: action != "down");
        if (point is not { } p) return;
        _fingerDown = action != "up";
        Enqueue(new TouchPoint(Finger, action, p.X, p.Y));
    }

    private void Enqueue(TouchPoint point)
    {
        // Keep only the newest waiting move of each finger.
        if (point.Action == "move")
        {
            var items = _pending.ToList();
            var last = items.FindLastIndex(item => item.PointerId == point.PointerId);
            if (last >= 0 && items[last].Action == "move")
            {
                items[last] = point;
                _pending.Clear();
                foreach (var item in items) _pending.Enqueue(item);
                return;
            }
        }
        _pending.Enqueue(point);
        if (!_sending) _ = DrainAsync();
    }

    private async Task DrainAsync()
    {
        _sending = true;
        try
        {
            while (_bridge is { IsReady: true } bridge && _pending.TryDequeue(out var point))
            {
                // Different fingers go out together so joystick and camera move at once.
                var batch = new List<TouchPoint> { point };
                while (_pending.TryPeek(out var next) && batch.All(item => item.PointerId != next.PointerId))
                    batch.Add(_pending.Dequeue());
                await bridge.SendTouchBatchAsync(batch, DateTimeOffset.UtcNow.ToUnixTimeNanoseconds(), 0);
            }
        }
        catch (Exception error)
        {
            _pending.Clear();
            _held.Clear();
            _fingerDown = false;
            if (_bridge is not null)
            {
                await StopTouchAsync();
                TouchStatus.Text = $"Mất cảm ứng: {error.Message} Hãy bật lại.";
                UpdateTouchButtons();
            }
        }
        finally { _sending = false; }
    }

    private async void Hardware_Click(object sender, RoutedEventArgs e)
    {
        if (_bridge is not { IsReady: true } bridge || sender is not Button { Tag: string tag }) return;
        var usage = ushort.Parse(tag);
        var page = CoreDeviceTouchProtocol.IndigoConsumerUsagePage;
        try
        {
            await bridge.SendButtonAsync(page, usage, "down");
            await Task.Delay(80);
            await bridge.SendButtonAsync(page, usage, "up");
        }
        catch (Exception error) { TouchStatus.Text = $"Không gửi được phím: {error.Message}"; }
    }

    private void Rotation_Click(object sender, RoutedEventArgs e)
    {
        if (Preview.Locked) StopAim();
        ReleaseKeys();
        _rotation = (RotationMode)(((int)_rotation + 1) % 3);
        RotationButton.Content = _rotation switch
        {
            RotationMode.Flipped => "Xoay: Đảo 180°",
            RotationMode.Off => "Xoay: Tắt",
            _ => "Xoay: Tự động",
        };
    }

    private void UpdateTouchButtons()
    {
        TouchButton.Content = _bridge is null ? "Bật cảm ứng" : "Tắt cảm ứng";
        TouchButton.IsEnabled = !_closing && _session != 0 && (_bridge is not null || _videoSize.Width != 0);
        HomeButton.IsEnabled = LockButton.IsEnabled = VolumeDownButton.IsEnabled =
            VolumeUpButton.IsEnabled = !_closing && _bridge is { IsReady: true };
        AimButton.IsEnabled = !_closing && _bridge is { IsReady: true };
        MapButton.IsEnabled = ClearKeysButton.IsEnabled = !_closing && _session != 0 && _videoSize.Width != 0;
        if (_videoSize.Width == 0 && _mapping)
        {
            _mapping = false;
            _picked = null;
            MapButton.Content = "Gán phím";
            UpdateMoveRing();
        }
    }
}
