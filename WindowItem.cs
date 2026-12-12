using System.ComponentModel;
using System.Windows.Media;

namespace WindowCenter;

public class WindowItem : INotifyPropertyChanged
{
    public WindowItem(IntPtr hwnd, string title, string processName)
    {
        Hwnd = hwnd;
        _title = title;
        _processName = processName;
    }

    public IntPtr Hwnd { get; }

    private string _title;
    public string Title
    {
        get => _title;
        set
        {
            if (_title == value) return;
            _title = value;
            Raise(nameof(Title));
            Raise(nameof(Initial));
        }
    }

    private string _processName;
    public string ProcessName
    {
        get => _processName;
        set
        {
            if (_processName == value) return;
            _processName = value;
            Raise(nameof(ProcessName));
        }
    }

    public ImageSource? Icon { get; set; }

    /// <summary>无图标时显示的占位字符。</summary>
    public string Initial
    {
        get
        {
            string t = (_title ?? string.Empty).Trim();
            return t.Length == 0 ? "?" : t.Substring(0, 1).ToUpperInvariant();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
