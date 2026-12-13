# 窗口居中（WindowCenter）

> **下载**：[Releases](https://github.com/Ciallooooo/WindowCenter/releases/latest) → `WindowCenter.exe`，59 KB 单文件，双击即用。

一个把任意窗口挪到屏幕正中央的小工具。**只移动位置，不改动尺寸**，不注入、不挂钩、不后台常驻。

- **单文件 exe，59 KB**，双击即用；Win10 / Win11 自带运行库，**不需要安装任何东西**
- 列出当前所有可见窗口（口径与 Alt+Tab 一致），支持搜索过滤
- **双击**列表中的任意一行，该窗口立刻居中
- 窗口在哪块显示器上，就居中到那块屏的工作区（自动避开任务栏）
- **记住上次的窗口位置**，下次打开还在原地；位置失效（拔了副屏等）会自动回落到居中
- 底栏 ⇹ 按钮可把**本工具自己**居中
- 自定义无边框圆角界面，跟随系统 DPI（PerMonitorV2，多屏混合缩放不模糊）

## 用法

1. 双击 `dist/WindowCenter.exe` 打开（可以随手拷到任何文件夹，甚至 U 盘）
2. 在列表里找到目标窗口（可输入标题或进程名过滤）
3. **双击**它 —— 完成

| 操作 | 效果 |
| --- | --- |
| 双击列表行 | 居中该窗口 |
| 选中后按 `Enter` | 居中该窗口 |
| 点底栏 ⇹ | 居中本工具自己 |
| `Ctrl + F` | 跳到搜索框 |
| `↑` / `↓` | 切换选中项 |
| `Esc` | 关闭本工具 |

其他说明：

- 列表每 2.5 秒自动刷新（窗口切到后台时暂停，省电），点右下角 ↻ 可手动刷新
- 最小化 / 已最大化的窗口不会移动，底部状态栏会提示原因
- 以管理员权限运行的窗口无法被普通权限程序移动，会提示「可能需要管理员权限」
- 想把它固定在任务栏：右键 `dist/WindowCenter.exe` → 固定到任务栏
- 窗口位置存在 `%LOCALAPPDATA%\WindowCenter\settings.ini`，删掉即可恢复默认居中

## 系统要求

Windows 10（1903 及以后）/ Windows 11，x64。运行库为系统自带的 **.NET Framework 4.8**，无需额外安装。

## 从源码构建

```bash
cd WindowCenter
dotnet build -c Release
# 产物：bin/Release/net48/WindowCenter.exe（单文件，直接可用）
```

## 项目结构

| 文件 | 作用 |
| --- | --- |
| `MainWindow.xaml` / `.cs` | 界面与交互（搜索、双击、状态提示、自动刷新、本窗口居中） |
| `WindowService.cs` | 窗口枚举与过滤、居中算法（SetWindowPos + SWP_NOSIZE）、屏幕可见性判断 |
| `Native.cs` | Win32 P/Invoke 声明（含 32/64 位兼容封装） |
| `Settings.cs` | 读写 `%LOCALAPPDATA%\WindowCenter\settings.ini`，记住窗口位置 |
| `WindowItem.cs` | 列表项数据模型 |
| `Diagnostics.cs` | 隐藏诊断：`WindowCenter.exe --dump` 导出所有窗口的过滤判定到 `%TEMP%\wc-dump.txt` |
| `app.manifest` | 管理员权限为 asInvoker，DPI 感知 PerMonitorV2 |

## 实现要点

- 居中位置 = 显示器工作区（`GetMonitorInfo` 的 `rcWork`）中心 − 窗口尺寸的一半，再调用
  `SetWindowPos(hwnd, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE)`。
  `SWP_NOSIZE` 保证尺寸一像素都不变，`SWP_NOACTIVATE` 保证目标窗口不会被抢到前台。
- 枚举过滤条件：可见、是顶层窗口（`GetAncestor(GA_ROOT)`）、有标题、非工具窗口
  （`WS_EX_TOOLWINDOW`）、未被 DWM 隐藏（`DWMWA_CLOAKED`，即不在其他虚拟桌面）。
- 窗口尺寸超过工作区时改为贴左上对齐，避免出现负坐标导致标题栏跑到屏幕外。
- 目标框架为 .NET Framework 4.8，因此体积只有几十 KB；`GetWindowLongPtr` / `GetClassLongPtr`
  在 32 位进程没有导出，`Native.cs` 里按 `IntPtr.Size` 自动切换 32/64 位 API。
- 窗口位置记忆：关闭时用 `GetWindowPlacement` 取「还原态」坐标（最小化/最大化状态下同样有效）写入
  `%LOCALAPPDATA%\WindowCenter\settings.ini`；下次启动若该位置仍落在某块屏幕的工作区内就恢复，否则回落到居中，
  避免换了显示器后窗口跑到看不见的地方。
