using System.Runtime.InteropServices;
using Mmx200Companion.Core.Shell;

namespace Mmx200Companion.App;

/// <summary>The Windows calls for the taskbar and for what WPF windows cannot do by themselves.</summary>
internal static class Native
{
    private const int DWMWA_CLOAK = 13;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    private const uint SWP_NOSIZE = 0x1;
    private const uint SWP_NOZORDER = 0x4;
    private const uint SWP_NOACTIVATE = 0x10;

    private const int SM_CXSMICON = 49;
    private const uint ABM_GETTASKBARPOS = 5;
    private const uint MONITOR_DEFAULTTOPRIMARY = 1;
    private const uint DefaultDpi = 96;

    /// <summary>
    /// The taskbar with the notification area, and the work area of its monitor. Falls back to the
    /// bottom of the primary monitor when there is no taskbar.
    /// </summary>
    public static (PixelRect Taskbar, TaskbarEdge Edge, PixelRect WorkArea) FindTaskbar()
    {
        var bar = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>() };
        var isFound = SHAppBarMessage(ABM_GETTASKBARPOS, ref bar) != 0;

        var monitor = isFound
            ? MonitorFromRect(in bar.rc, MONITOR_DEFAULTTOPRIMARY)
            : MonitorFromPoint(default, MONITOR_DEFAULTTOPRIMARY);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref info);

        return isFound
            ? (bar.rc, (TaskbarEdge)bar.uEdge, info.rcWork)
            : (info.rcMonitor with { Top = info.rcMonitor.Bottom }, TaskbarEdge.Bottom, info.rcWork);
    }

    /// <summary>The size of an icon in the notification area, in pixels.</summary>
    public static int GetTrayIconSize()
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        var dpi = taskbar == 0 ? 0 : GetDpiForWindow(taskbar);
        return GetSystemMetricsForDpi(SM_CXSMICON, dpi == 0 ? DefaultDpi : dpi);
    }

    /// <summary>Moves a window without changing its size or activating it, in pixels.</summary>
    public static void Move(nint window, int x, int y) =>
        SetWindowPos(window, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

    /// <summary>Gives a window without title bar the round corners and the shadow of Windows 11.</summary>
    public static void RoundCorners(nint window) =>
        SetAttribute(window, DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_ROUND);

    /// <summary>Keeps a window off the screen, although it is shown in all other respects.</summary>
    public static void Cloak(nint window, bool isCloaked) =>
        SetAttribute(window, DWMWA_CLOAK, isCloaked ? 1 : 0);

    // Only changes the looks, so it does not matter if this version of Windows cannot do it.
    private static void SetAttribute(nint window, int attribute, int value) =>
        _ = DwmSetWindowAttribute(window, attribute, in value, sizeof(int));

    [DllImport("shell32.dll")]
    private static extern nint SHAppBarMessage(uint message, ref APPBARDATA data);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromRect(in PixelRect rect, uint flags);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MONITORINFO info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string className, string? title);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    // PixelRect has the same layout as RECT.
    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public int cbSize;
        public nint hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public PixelRect rc;
        public nint lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public PixelRect rcMonitor;
        public PixelRect rcWork;
        public uint dwFlags;
    }
}
