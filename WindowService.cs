using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WindowCenter;

internal struct WindowEntry
{
    public WindowEntry(IntPtr hwnd, string title, string processName)
    {
        Hwnd = hwnd;
        Title = title;
        ProcessName = processName;
    }

    public IntPtr Hwnd { get; }
    public string Title { get; }
    public string ProcessName { get; }
}

internal enum CenterResult
{
    Success,
    AlreadyCentered,
    Closed,
    Minimized,
    Maximized,
    Failed
}

internal static class WindowService
{
    private static readonly HashSet<string> IgnoredClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
        "Windows.UI.Core.CoreWindow", "ApplicationManager_DesktopShellWindow",
        "XamlExplorerHostIslandWindow", "MultitaskingViewFrame",
        "ForegroundStaging", "TaskListThumbnailWnd", "SysShadow"
    };

    private static readonly HashSet<string> IgnoredTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Program Manager", "Default IME", "MSCTFIME UI", "Windows Input Experience",
        "Windows 输入体验", "CiceroUIWndFrame"
    };

    private static int _ownPid = Process.GetCurrentProcess().Id;

    /// <summary>按 Z 序（最前优先）枚举可作为目标的应用窗口。</summary>
    public static List<WindowEntry> Enumerate()
    {
        var list = new List<WindowEntry>(64);
        Native.EnumWindows((hwnd, _) =>
        {
            if (TryDescribe(hwnd, out var entry)) list.Add(entry);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    internal static bool TryDescribe(IntPtr hwnd, out WindowEntry entry)
    {
        entry = default;

        if (!Native.IsWindowVisible(hwnd)) return false;
        if (Native.GetAncestor(hwnd, Native.GA_ROOT) != hwnd) return false;

        int len = Native.GetWindowTextLengthW(hwnd);
        if (len <= 0) return false;

        var sb = new StringBuilder(len + 2);
        if (Native.GetWindowTextW(hwnd, sb, sb.Capacity) == 0) return false;
        string title = sb.ToString().Trim();
        if (title.Length == 0) return false;
        if (IgnoredTitles.Contains(title)) return false;

        long exStyle = Native.GetWindowExStyle(hwnd);
        if ((exStyle & Native.WS_EX_TOOLWINDOW) != 0) return false;

        // 被 DWM 隐藏的窗口（UWP 后台窗口、虚拟桌面切换遗留等）
        if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return false;

        var cls = new StringBuilder(256);
        Native.GetClassNameW(hwnd, cls, cls.Capacity);
        string className = cls.ToString();
        if (IgnoredClasses.Contains(className)) return false;

        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == _ownPid) return false;

        string procName = string.Empty;
        try { procName = Process.GetProcessById((int)pid).ProcessName; }
        catch { /* 系统进程可能拒绝访问 */ }

        entry = new WindowEntry(hwnd, title, procName);
        return true;
    }

    public static ImageSource? GetIcon(IntPtr hwnd)
    {
        IntPtr hIcon = Native.SendMessageW(hwnd, Native.WM_GETICON, (IntPtr)Native.ICON_BIG, IntPtr.Zero);
        if (hIcon == IntPtr.Zero)
            hIcon = Native.SendMessageW(hwnd, Native.WM_GETICON, (IntPtr)Native.ICON_SMALL2, IntPtr.Zero);
        if (hIcon == IntPtr.Zero)
            hIcon = Native.SendMessageW(hwnd, Native.WM_GETICON, (IntPtr)Native.ICON_SMALL, IntPtr.Zero);
        if (hIcon == IntPtr.Zero)
            hIcon = Native.GetWindowClassIcon(hwnd);
        if (hIcon == IntPtr.Zero) return null;

        try
        {
            var src = Imaging.CreateBitmapSourceFromHIcon(
                hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>保持尺寸不变，把窗口移动到所在显示器工作区的正中央。</summary>
    public static CenterResult Center(IntPtr hwnd)
    {
        if (!Native.IsWindow(hwnd)) return CenterResult.Closed;
        if (Native.IsIconic(hwnd)) return CenterResult.Minimized;
        if (Native.IsZoomed(hwnd)) return CenterResult.Maximized;

        if (!Native.GetWindowRect(hwnd, out RECT rect)) return CenterResult.Failed;

        IntPtr monitor = Native.MonitorFromWindow(hwnd, Native.MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!Native.GetMonitorInfoW(monitor, ref info)) return CenterResult.Failed;

        RECT work = info.rcWork;
        int x = work.Left + (work.Width - rect.Width) / 2;
        int y = work.Top + (work.Height - rect.Height) / 2;

        // 窗口比工作区还大时居中会产生负坐标，改为贴边，保证标题栏仍可操作
        if (rect.Width >= work.Width) x = work.Left;
        if (rect.Height >= work.Height) y = work.Top;

        if (Math.Abs(x - rect.Left) <= 1 && Math.Abs(y - rect.Top) <= 1)
            return CenterResult.AlreadyCentered;

        bool ok = Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);

        return ok ? CenterResult.Success : CenterResult.Failed;
    }

    /// <summary>取窗口在"还原状态"下的左上角（最小化/最大化时依然有效）。</summary>
    public static bool TryGetNormalPosition(IntPtr hwnd, out int left, out int top)
    {
        left = 0;
        top = 0;

        var wp = new WINDOWPLACEMENT
        {
            length = Marshal.SizeOf<WINDOWPLACEMENT>()
        };
        if (!Native.GetWindowPlacement(hwnd, ref wp)) return false;

        left = wp.rcNormalPosition.Left;
        top = wp.rcNormalPosition.Top;
        return true;
    }

    /// <summary>该物理坐标点是否落在某块显示器的工作区内。</summary>
    public static bool IsPointOnAnyScreen(int x, int y)
    {
        var areas = new List<RECT>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
            (IntPtr hMon, IntPtr hdc, ref RECT rect, IntPtr data) =>
            {
                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (Native.GetMonitorInfoW(hMon, ref info)) areas.Add(info.rcWork);
                return true;
            }, IntPtr.Zero);

        foreach (var a in areas)
        {
            if (x >= a.Left && x < a.Right && y >= a.Top && y < a.Bottom) return true;
        }
        return false;
    }
}
