using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Point = System.Windows.Point;

namespace DeskTask;

// Keep the WPF window top-level. Rainmeter uses a desktop z-order band and
// tracks when Explorer shows the desktop; it does not rely on a permanent
// topmost window or on making the widget a child of the wallpaper surface.
public sealed class DesktopHostManager : IDisposable
{
    private readonly Window _window;
    private readonly DispatcherTimer _watcher;
    private readonly WinEventDelegate _winEventDelegate;
    private IntPtr _winEventHook;
    private bool _userHidden;

    public DesktopHostManager(Window window)
    {
        _window = window;
        _winEventDelegate = OnForegroundChanged;
        _winEventHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero,
            _winEventDelegate, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        _watcher = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _watcher.Tick += (_, _) => UpdateDesktopZOrder();
        _watcher.Start();
    }

    public bool Attach(bool activate = true)
    {
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (hwnd == IntPtr.Zero) return false;
        ShowWindow(hwnd, SW_SHOWNOACTIVATE);
        SetWindowPos(hwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        if (activate) _window.Activate();
        return true;
    }

    public void ShowAndActivate()
    {
        _userHidden = false;
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (hwnd == IntPtr.Zero) return;
        if (!_window.IsVisible) _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        ShowWindow(hwnd, SW_RESTORE);
        SetWindowPos(hwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        _window.Activate();
        SetForegroundWindow(hwnd);
    }

    public void SetUserHidden(bool hidden) => _userHidden = hidden;

    public Point GetScreenPosition()
    {
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var rect)) return new Point(rect.Left, rect.Top);
        return new Point(_window.Left, _window.Top);
    }

    public void MoveToScreen(double screenX, double screenY)
    {
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (hwnd != IntPtr.Zero) SetWindowPos(hwnd, IntPtr.Zero, (int)Math.Round(screenX), (int)Math.Round(screenY), 0, 0,
            SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    private void OnForegroundChanged(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (!_window.Dispatcher.HasShutdownStarted)
            _window.Dispatcher.BeginInvoke(UpdateDesktopZOrder, DispatcherPriority.Background);
    }

    private void UpdateDesktopZOrder()
    {
        if (_userHidden) return;
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
        var desktop = IsDesktopForeground();
        var foreground = GetForegroundWindow();
        if (desktop)
        {
            if (!_window.IsVisible) _window.Show();
            if (IsIconic(hwnd) || !IsWindowVisible(hwnd)) ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        }
        else
        {
            if (foreground != hwnd)
            {
                SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
        }
    }

    private static bool IsDesktopForeground()
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero) return false;
        if (foreground == GetShellWindow()) return true;
        var progman = FindWindow("Progman", "Program Manager");
        if (foreground == progman) return true;
        var desktopHost = GetDesktopIconsHost();
        if (foreground == desktopHost && desktopHost != IntPtr.Zero) return true;
        var className = new StringBuilder(64);
        GetClassName(foreground, className, className.Capacity);
        if (className.ToString() == "WorkerW")
        {
            var defView = FindWindowEx(foreground, IntPtr.Zero, "SHELLDLL_DefView", "");
            return defView != IntPtr.Zero;
        }
        return false;
    }

    private static IntPtr GetDesktopIconsHost()
    {
        var progman = FindWindow("Progman", "Program Manager");
        if (progman == IntPtr.Zero) return IntPtr.Zero;
        if (FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", "") != IntPtr.Zero) return progman;
        IntPtr found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            if (FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", "") == IntPtr.Zero) return true;
            found = hwnd; return false;
        }, IntPtr.Zero);
        return found;
    }

    public void Dispose()
    {
        _watcher.Stop();
        if (_winEventHook != IntPtr.Zero) { UnhookWinEvent(_winEventHook); _winEventHook = IntPtr.Zero; }
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
    private delegate void WinEventDelegate(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003, WINEVENT_OUTOFCONTEXT = 0x0000, WINEVENT_SKIPOWNPROCESS = 0x0002;
    private const int SW_SHOWNOACTIVATE = 4, SW_RESTORE = 9;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;
    private static readonly IntPtr HWND_TOP = IntPtr.Zero, HWND_BOTTOM = new(1), HWND_TOPMOST = new(-1), HWND_NOTOPMOST = new(-2);
    [StructLayout(LayoutKind.Sequential)] private struct RectNative { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? className, string? windowName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string? className, string? windowName);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RectNative rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr eventHookAssembly, WinEventDelegate callback, uint processId, uint threadId, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
}
