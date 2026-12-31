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

    private bool _pressed;
    private double _x, _y;

    // action is "down", "move" or "up"; all values are client pixels.
    public event Action<string, double, double, double, double>? Pointer;

    protected override nint WndProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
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
