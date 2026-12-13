using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WindowCenter;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<WindowItem> _items = new();
    private readonly ICollectionView _view;
    private readonly DispatcherTimer _autoRefresh;
    private readonly DispatcherTimer _toastTimer;

    private static readonly Brush AccentBrush = new SolidColorBrush(Color.FromRgb(0x3D, 0x6D, 0xF5));
    private static readonly Brush WarnBrush = new SolidColorBrush(Color.FromRgb(0xC0, 0x5A, 0x1E));
    private static readonly Brush SubBrush = new SolidColorBrush(Color.FromRgb(0x8A, 0x90, 0x9B));

    private bool _busy;
    private IntPtr _hwnd = IntPtr.Zero;

    public MainWindow()
    {
        InitializeComponent();

        _view = CollectionViewSource.GetDefaultView(_items);
        _view.Filter = FilterItem;
        WindowList.ItemsSource = _view;

        _autoRefresh = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(2500)
        };
        _autoRefresh.Tick += (_, _) => Refresh();

        _toastTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(2400)
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            RestoreStatus();
        };

        Loaded += (_, _) =>
        {
            Refresh();
            _autoRefresh.Start();
        };

        Activated += (_, _) => Refresh();
        Deactivated += (_, _) => _autoRefresh.Stop();
        Closed += (_, _) =>
        {
            _autoRefresh.Stop();
            _toastTimer.Stop();
        };

        PreviewKeyDown += OnPreviewKeyDown;
    }

    // ── 窗口位置记忆 ────────────────────────────────────────────

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        RestoreWindowPosition();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_hwnd != IntPtr.Zero && WindowService.TryGetNormalPosition(_hwnd, out int left, out int top))
            Settings.SaveWindowPosition(left, top);
    }

    private void RestoreWindowPosition()
    {
        if (_hwnd == IntPtr.Zero) return;

        // 标题栏上取一个点做可见性判断，避免记住的位置落在已拔掉的显示器上
        if (Settings.TryLoadWindowPosition(out int left, out int top)
            && WindowService.IsPointOnAnyScreen(left + 80, top + 36))
        {
            Native.SetWindowPos(_hwnd, IntPtr.Zero, left, top, 0, 0,
                Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            return;
        }

        // 首次运行，或上次的位置已失效 → 居中显示
        WindowService.Center(_hwnd);
    }

    // ── 列表刷新 ────────────────────────────────────────────────

    private void Refresh()
    {
        if (_busy || !IsLoaded) return;
        _busy = true;
        try
        {
            var found = WindowService.Enumerate();
            var selected = (WindowList.SelectedItem as WindowItem)?.Hwnd;

            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (!Contains(found, _items[i].Hwnd)) _items.RemoveAt(i);
            }

            for (int target = 0; target < found.Count; target++)
            {
                var entry = found[target];
                int current = IndexOf(entry.Hwnd);

                if (current < 0)
                {
                    _items.Insert(target, new WindowItem(entry.Hwnd, entry.Title, entry.ProcessName)
                    {
                        Icon = WindowService.GetIcon(entry.Hwnd)
                    });
                }
                else
                {
                    var item = _items[current];
                    item.Title = entry.Title;
                    item.ProcessName = entry.ProcessName;
                    if (current != target) _items.Move(current, target);
                }
            }

            while (_items.Count > found.Count) _items.RemoveAt(_items.Count - 1);

            if (selected.HasValue && selected.Value != IntPtr.Zero)
            {
                int idx = IndexOf(selected.Value);
                if (idx >= 0) WindowList.SelectedIndex = idx;
            }

            UpdateEmptyHint();
            RestoreStatus();
        }
        finally
        {
            _busy = false;
        }
    }

    private static bool Contains(List<WindowEntry> list, IntPtr hwnd)
    {
        foreach (var e in list) if (e.Hwnd == hwnd) return true;
        return false;
    }

    private int IndexOf(IntPtr hwnd)
    {
        for (int i = 0; i < _items.Count; i++) if (_items[i].Hwnd == hwnd) return i;
        return -1;
    }

    private bool FilterItem(object obj)
    {
        string q = SearchBox.Text.Trim();
        if (q.Length == 0) return true;
        if (obj is not WindowItem item) return false;
        return item.Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
            || item.ProcessName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void UpdateEmptyHint()
    {
        bool empty = _view.IsEmpty;
        EmptyHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        EmptyHint.Text = _items.Count == 0
            ? "没有可居中的窗口"
            : "没有匹配的窗口";
    }

    private void RestoreStatus()
    {
        if (_toastTimer.IsEnabled) return;
        int total = _items.Count;
        StatusText.Foreground = SubBrush;
        StatusText.Text = total == 0
            ? "双击列表中的窗口即可居中"
            : $"共 {total} 个窗口 · 双击即可居中";
    }

    private void Toast(string message, Brush brush)
    {
        StatusText.Foreground = brush;
        StatusText.Text = message;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ── 居中 ────────────────────────────────────────────────────

    private void CenterSelected()
    {
        if (WindowList.SelectedItem is not WindowItem item) return;

        switch (WindowService.Center(item.Hwnd))
        {
            case CenterResult.Success:
                Toast($"已居中：{item.Title}", AccentBrush);
                break;
            case CenterResult.AlreadyCentered:
                Toast("该窗口已在屏幕中央", SubBrush);
                break;
            case CenterResult.Minimized:
                Toast("该窗口已最小化，请先还原", WarnBrush);
                break;
            case CenterResult.Maximized:
                Toast("该窗口已最大化，无需居中", WarnBrush);
                break;
            case CenterResult.Closed:
                Toast("该窗口已关闭", WarnBrush);
                Refresh();
                break;
            default:
                Toast("无法移动该窗口（可能需要管理员权限）", WarnBrush);
                break;
        }
    }

    private void WindowList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (WindowList.SelectedItem is not WindowItem) return;
        CenterSelected();
        e.Handled = true;
    }

    // ── 界面交互 ────────────────────────────────────────────────

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _view.Refresh();
        UpdateEmptyHint();

        // 过滤后自动选中第一条，便于直接按回车居中
        if (WindowList.SelectedItem == null && WindowList.Items.Count > 0)
            WindowList.SelectedIndex = 0;
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        Refresh();
        Toast("列表已刷新", SubBrush);
    }

    private void CenterSelf_Click(object sender, RoutedEventArgs e)
    {
        if (_hwnd == IntPtr.Zero) return;

        switch (WindowService.Center(_hwnd))
        {
            case CenterResult.Success:
                Toast("本窗口已居中", AccentBrush);
                break;
            case CenterResult.AlreadyCentered:
                Toast("本窗口已在屏幕中央", SubBrush);
                break;
            case CenterResult.Minimized:
                Toast("窗口已最小化，请先还原", WarnBrush);
                break;
            default:
                Toast("本窗口居中失败", WarnBrush);
                break;
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        try { DragMove(); } catch { /* 拖动过程中的无效状态忽略 */ }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if (WindowList.SelectedItem == null && WindowList.Items.Count > 0)
                WindowList.SelectedIndex = 0;
            CenterSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && !WindowList.IsKeyboardFocusWithin && WindowList.Items.Count > 0)
        {
            WindowList.SelectedIndex = Math.Min(WindowList.SelectedIndex + 1, WindowList.Items.Count - 1);
            WindowList.ScrollIntoView(WindowList.SelectedItem);
            e.Handled = true;
        }
    }
}
