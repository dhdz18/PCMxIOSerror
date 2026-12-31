using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace IPhoneView.Controls;

public sealed class NativePreviewHost : HwndHost
{
    private const int ChildPreviewStyle = 0x50000004; // WS_CHILD | WS_VISIBLE | SS_BLACKRECT

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowEx(
        int extendedStyle, string className, string windowName, int style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint hwnd, out Rect rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(nint hwnd, ref Point point);

    [DllImport("user32.dll")]
    private static extern bool ClipCursor(ref Rect rect);

    [DllImport("user32.dll")]
    private static extern bool ClipCursor(nint none);

    [DllImport("user32.dll")]
    private static extern int ShowCursor(bool show);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    private Point _center;

    // While locked the cursor is hidden and held at the centre; only its movement is reported.
    public bool Locked { get; private set; }
    public event Action<int, int>? Look;
    public event Action<bool, bool>? Button; // (right button, pressed), only while locked
    public event Action? LockLost;

    public void Lock()
    {
        if (Locked || Handle == 0 || !GetClientRect(Handle, out var rect)) return;
        var origin = new Point();
        ClientToScreen(Handle, ref origin);
        var screen = new Rect
        {
            Left = origin.X, Top = origin.Y,
            Right = origin.X + rect.Right, Bottom = origin.Y + rect.Bottom
        };
        _center = new Point { X = origin.X + rect.Right / 2, Y = origin.Y + rect.Bottom / 2 };
        SetCapture(Handle);
        SetCursorPos(_center.X, _center.Y);
        ClipCursor(ref screen);
        ShowCursor(false);
        Locked = true;
    }

    public void Unlock()
    {
        if (!Locked) return;
        Locked = false;
        ClipCursor(0);
        ShowCursor(true);
        ReleaseCapture();
    }

    private bool _pressed, _rightPressed;
    private double _x, _y;

    // action is "down", "move" or "up"; all values are client pixels.
    public event Action<string, double, double, double, double>? Pointer;

    protected override nint WndProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (Locked)
        {
            switch (message)
            {
                case 0x0200: // WM_MOUSEMOVE
                    if (GetCursorPos(out var now) && (now.X != _center.X || now.Y != _center.Y))
                    {
                        Look?.Invoke(now.X - _center.X, now.Y - _center.Y);
                        SetCursorPos(_center.X, _center.Y);
                    }
                    handled = true;
                    return 0;
                case 0x0201 or 0x0203 or 0x0202: // left button
                    Button?.Invoke(false, message != 0x0202);
                    handled = true;
                    return 0;
                case 0x0204 or 0x0206 or 0x0205: // right button
                    Button?.Invoke(true, message != 0x0205);
                    handled = true;
                    return 0;
                case 0x0215: // WM_CAPTURECHANGED
                    Unlock();
                    LockLost?.Invoke();
                    break;
            }
        }

        switch (message)
        {
            case 0x0084: // WM_NCHITTEST: a STATIC window is click-through by default.
                handled = true;
                return 1; // HTCLIENT
            case 0x0201: // WM_LBUTTONDOWN
            case 0x0203: // WM_LBUTTONDBLCLK
                _pressed = true;
                SetCapture(hwnd);
                Raise("down", hwnd, lParam);
                handled = true;
                break;
            case 0x0204 or 0x0206: // right button down
                _rightPressed = true;
                SetCapture(hwnd);
                Raise("rightdown", hwnd, lParam);
                handled = true;
                break;
            case 0x0205 when _rightPressed: // right button up
                _rightPressed = false;
                Raise("rightup", hwnd, lParam);
                if (!_pressed) ReleaseCapture();
                handled = true;
                break;
            case 0x0215 when _rightPressed:
                _rightPressed = false;
                Report("rightup", hwnd);
                if (_pressed) { _pressed = false; Report("up", hwnd); }
                break;
            case 0x0200 when _pressed: // WM_MOUSEMOVE
                Raise("move", hwnd, lParam);
                handled = true;
                break;
            case 0x0202 when _pressed: // WM_LBUTTONUP
                _pressed = false;
                Raise("up", hwnd, lParam);
                ReleaseCapture();
                handled = true;
                break;
            case 0x0215 when _pressed: // WM_CAPTURECHANGED: never leave a finger held down.
                _pressed = false;
                Report("up", hwnd);
                break;
        }
        return handled ? 0 : base.WndProc(hwnd, message, wParam, lParam, ref handled);
    }

    private void Raise(string action, nint hwnd, nint lParam)
    {
        _x = (short)((long)lParam & 0xFFFF);
        _y = (short)(((long)lParam >> 16) & 0xFFFF);
        Report(action, hwnd);
    }

    private void Report(string action, nint hwnd)
    {
        if (GetClientRect(hwnd, out var rect))
            Pointer?.Invoke(action, _x, _y, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        var window = CreateWindowEx(0, "STATIC", "", ChildPreviewStyle,
            0, 0, 1, 1, hwndParent.Handle, 0, 0, 0);
        if (window == 0) throw new Win32Exception();
        return new HandleRef(this, window);
    }

    protected override void DestroyWindowCore(HandleRef hwnd) => DestroyWindow(hwnd.Handle);
}
