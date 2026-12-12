using System.Text;

namespace WindowCenter;

internal static class Diagnostics
{
    /// <summary>导出所有顶层窗口的判定细节，用于排查过滤逻辑。</summary>
    public static void Dump(string path)
    {
        var sb = new StringBuilder();
        int total = 0, kept = 0;

        Native.EnumWindows((hwnd, _) =>
        {
            total++;
            int len = Native.GetWindowTextLengthW(hwnd);
            var tb = new StringBuilder(Math.Max(len + 2, 8));
            Native.GetWindowTextW(hwnd, tb, tb.Capacity);
            string title = tb.ToString().Trim();

            var cb = new StringBuilder(256);
            Native.GetClassNameW(hwnd, cb, cb.Capacity);
            string cls = cb.ToString();

            bool visible = Native.IsWindowVisible(hwnd);
            bool isRoot = Native.GetAncestor(hwnd, Native.GA_ROOT) == hwnd;
            long ex = Native.GetWindowExStyle(hwnd);
            bool tool = (ex & Native.WS_EX_TOOLWINDOW) != 0;
            int hr = Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int));
            Native.GetWindowThreadProcessId(hwnd, out uint pid);

            bool accepted = WindowService.TryDescribe(hwnd, out WindowEntry _);
            if (accepted) kept++;

            if (title.Length > 0 || accepted)
            {
                sb.AppendLine(string.Join(" | ",
                    hwnd, visible ? "vis" : "HID", isRoot ? "root" : "child",
                    tool ? "TOOL" : "-", cloaked != 0 ? "CLOAK" : "-",
                    "hr=" + hr, "pid=" + pid, "cls=" + cls, "title=" + title,
                    accepted ? "KEEP" : "drop"));
            }

            return true;
        }, IntPtr.Zero);

        sb.Insert(0, $"total={total} kept={kept}\r\n");
        System.IO.File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }
}
