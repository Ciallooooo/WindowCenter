using System.Globalization;
using System.IO;

namespace WindowCenter;

/// <summary>
/// 极简配置存储：把上次窗口位置记在 %LOCALAPPDATA%\WindowCenter\settings.ini。
/// 读写失败一律静默忽略，不影响主流程。
/// </summary>
internal static class Settings
{
    private const string KeyLeft = "WindowLeft";
    private const string KeyTop = "WindowTop";

    private static readonly string Directory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowCenter");

    private static readonly string FilePath = Path.Combine(Directory, "settings.ini");

    public static bool TryLoadWindowPosition(out int left, out int top)
    {
        left = 0;
        top = 0;

        try
        {
            if (!File.Exists(FilePath)) return false;

            int? l = null;
            int? t = null;

            foreach (string line in File.ReadAllLines(FilePath))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();

                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                    continue;

                if (string.Equals(key, KeyLeft, StringComparison.OrdinalIgnoreCase)) l = parsed;
                else if (string.Equals(key, KeyTop, StringComparison.OrdinalIgnoreCase)) t = parsed;
            }

            if (l == null || t == null) return false;

            // 明显异常的数值直接丢弃，避免把窗口放到不可见的地方
            if (Math.Abs(l.Value) > 32000 || Math.Abs(t.Value) > 32000) return false;

            left = l.Value;
            top = t.Value;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void SaveWindowPosition(int left, int top)
    {
        try
        {
            if (!System.IO.Directory.Exists(Directory))
                System.IO.Directory.CreateDirectory(Directory);

            string content =
                "# 窗口居中 WindowCenter 配置\n" +
                KeyLeft + "=" + left.ToString(CultureInfo.InvariantCulture) + "\n" +
                KeyTop + "=" + top.ToString(CultureInfo.InvariantCulture) + "\n";

            File.WriteAllText(FilePath, content, System.Text.Encoding.UTF8);
        }
        catch
        {
            // 磁盘只读、目录无权限等情况直接忽略
        }
    }
}
