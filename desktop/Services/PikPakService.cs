using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using Microsoft.Win32;
using MikanMagnetApp.Models;

namespace MikanMagnetApp.Services;

public static class PikPakService
{
    private const int SW_SHOWNOACTIVATE = 4;
    private const int SW_RESTORE = 9;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private static readonly IntPtr HWND_BOTTOM = new(1);
    private const uint PW_RENDERFULLCONTENT = 0x00000002;
    private const uint WM_SETFOCUS = 0x0007;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;
    private const uint WM_CHAR = 0x0102;
    private const uint WM_MOUSEMOVE = 0x0200;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_LBUTTONDBLCLK = 0x0203;
    private const uint WM_RBUTTONDOWN = 0x0204;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_MOUSEWHEEL = 0x020A;
    private const int MK_LBUTTON = 0x0001;
    private const int MK_RBUTTON = 0x0002;
    private const ushort VK_RETURN = 0x0D;
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_ESCAPE = 0x1B;
    private const ushort VK_DELETE = 0x2E;
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;
    private const uint DIB_RGB_COLORS = 0;
    private const uint WM_GETOBJECT = 0x003D;
    private const uint SMTO_ABORTIFHUNG = 0x0002;
    private const int OBJID_CLIENT = -4;
    private const int UIA_ROOT_OBJECT_ID = -25;

    private static readonly HashSet<string> GenericUiLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "My Pack", "全部文件", "最近保存", "名称", "大小", "修改时间", "云下载", "下载",
        "排序", "刷新", "搜索", "回收站", "我的分享", "PC 上的下载", "播放历史", "已加星标",
        "帮助中心", "兑换码", "Premium", "All Files", "Recent"
    };

    private static readonly string[] ConfirmButtonKeywords =
    {
        "高速云下载", "立即云下载", "开始云下载", "立即创建", "创建任务", "立即下载", "开始下载",
        "保存到云盘", "立即保存", "立即添加", "云添加", "云下载", "创建", "确定", "添加",
        "Download", "Create", "Add", "Confirm"
    };

    private static readonly string[] ExcludeButtonKeywords =
    {
        "取消", "关闭", "修改", "删除", "设置", "退出", "最小化", "最大化", "还原",
        "Cancel", "Close", "Delete", "Setting", "Minimize", "Maximize"
    };

    private static readonly HashSet<string> StopTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "1080p", "720p", "2160p", "4k", "480p", "1920x1080", "1280x720",
        "hevc", "avc", "av1", "x264", "x265", "h264", "h265", "aac", "flac",
        "10bit", "8bit", "mp4", "mkv", "webrip", "web-dl", "bdrip", "tvrip",
        "chs", "cht", "gb", "big5", "jpsc", "jptc", "raw", "fin", "ass",
        "简中", "繁中", "简繁", "内封", "内嵌", "外挂", "无字", "无中字", "合集", "全集",
        "baha", "cr", "bilibili", "b-global", "v2"
    };

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines, byte[] lpvBits, ref BITMAPINFO lpbi, uint uUsage);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors0;
    }

    /// <summary>
    /// Writes Unicode text to the Windows clipboard atomically with retries (avoids WPF OleFlushClipboard 0x800401D0 lock races with PikPak).
    /// </summary>
    public static bool TrySetClipboardText(string text, out string errorMessage, int maxAttempts = 12, int delayMs = 35)
    {
        text ??= "";
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                if (!OpenClipboard(IntPtr.Zero))
                {
                    Thread.Sleep(delayMs);
                    continue;
                }

                var hGlobal = IntPtr.Zero;
                var transferred = false;
                try
                {
                    if (!EmptyClipboard())
                    {
                        Thread.Sleep(delayMs);
                        continue;
                    }

                    var byteCount = checked((UIntPtr)((text.Length + 1) * sizeof(char)));
                    hGlobal = GlobalAlloc(GMEM_MOVEABLE, byteCount);
                    if (hGlobal == IntPtr.Zero)
                    {
                        Thread.Sleep(delayMs);
                        continue;
                    }

                    var ptr = GlobalLock(hGlobal);
                    if (ptr == IntPtr.Zero)
                    {
                        GlobalFree(hGlobal);
                        hGlobal = IntPtr.Zero;
                        Thread.Sleep(delayMs);
                        continue;
                    }

                    try
                    {
                        var chars = text.ToCharArray();
                        if (chars.Length > 0)
                        {
                            Marshal.Copy(chars, 0, ptr, chars.Length);
                        }
                        Marshal.WriteInt16(ptr, chars.Length * sizeof(char), 0);
                    }
                    finally
                    {
                        GlobalUnlock(hGlobal);
                    }

                    if (SetClipboardData(CF_UNICODETEXT, hGlobal) != IntPtr.Zero)
                    {
                        transferred = true;
                        errorMessage = "";
                        return true;
                    }

                    GlobalFree(hGlobal);
                    hGlobal = IntPtr.Zero;
                }
                finally
                {
                    if (!transferred && hGlobal != IntPtr.Zero)
                    {
                        GlobalFree(hGlobal);
                    }
                    CloseClipboard();
                }
            }
            catch
            {
                // Retry on transient Win32 clipboard lock errors
            }

            Thread.Sleep(delayMs);
        }

        errorMessage = "剪贴板正被其他程序占用，请稍后重试";
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public static string ExtractExePathFromCommand(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return "";
        var trimmed = command.Trim();
        if (trimmed.StartsWith('"'))
        {
            var endQuote = trimmed.IndexOf('"', 1);
            if (endQuote > 1) return trimmed.Substring(1, endQuote - 1);
        }

        var exeIdx = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIdx > 0) return trimmed.Substring(0, exeIdx + 4);
        return "";
    }

    public static string DetectLocalPikPakExe()
    {
        string?[] candidates =
        {
            ReadCommandFromRegistry(Registry.CurrentUser, @"Software\Classes\pikpak\shell\open\command"),
            ReadCommandFromRegistry(Registry.ClassesRoot, @"pikpak\shell\open\command"),
            ReadCommandFromRegistry(Registry.CurrentUser, @"Software\Classes\magnet\shell\open\command"),
            ReadCommandFromRegistry(Registry.ClassesRoot, @"magnet\shell\open\command")
        };

        foreach (var rawCmd in candidates)
        {
            var exePath = ExtractExePathFromCommand(rawCmd);
            if (!string.IsNullOrEmpty(exePath) &&
                exePath.Contains("PikPak", StringComparison.OrdinalIgnoreCase) &&
                File.Exists(exePath))
            {
                return exePath;
            }
        }

        return "";
    }

    private static string? ReadCommandFromRegistry(RegistryKey root, string subKeyPath)
    {
        try
        {
            using var key = root.OpenSubKey(subKeyPath);
            return key?.GetValue(null) as string;
        }
        catch
        {
            return null;
        }
    }

    public static string ResolvePikPakExePath(string? configuredExePath)
    {
        if (!string.IsNullOrWhiteSpace(configuredExePath) && File.Exists(configuredExePath.Trim()))
        {
            return configuredExePath.Trim();
        }
        return DetectLocalPikPakExe();
    }

    public static (bool Ok, string Message) OpenPikPakClient(string? configuredExePath)
    {
        var exePath = ResolvePikPakExePath(configuredExePath);
        if (string.IsNullOrEmpty(exePath))
        {
            return (false, "未检测到本地 PikPak.exe，请在「配置」中手动指定路径");
        }

        try
        {
            var handles = FindPikPakWindowHandles();
            if (handles.Count > 0)
            {
                BringWindowToFront(handles[0]);
                return (true, "已激活本地 PikPak 客户端");
            }

            LaunchPikPakWithAccessibility(exePath);
            return (true, "已以自动识别模式启动 PikPak 客户端");
        }
        catch (Exception ex)
        {
            return (false, $"打开 PikPak 客户端失败：{ex.Message}");
        }
    }

    public static (bool Ok, string Message) RestartPikPakWithAccessibility(string? configuredExePath)
    {
        var exePath = ResolvePikPakExePath(configuredExePath);
        if (string.IsNullOrEmpty(exePath))
        {
            return (false, "未检测到本地 PikPak.exe，请先手动选择路径");
        }

        try
        {
            foreach (var proc in Process.GetProcessesByName("PikPak"))
            {
                try { proc.Kill(); } catch { /* ignore */ }
                proc.Dispose();
            }
            Thread.Sleep(700);
            LaunchPikPakWithAccessibility(exePath);
            return (true, "已重启 PikPak 并启用无障碍元素识别模式");
        }
        catch (Exception ex)
        {
            return (false, $"重启 PikPak 失败：{ex.Message}");
        }
    }

    private static void LaunchPikPakWithAccessibility(string exePath)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = false
        };
        psi.ArgumentList.Add("--force-renderer-accessibility");
        Process.Start(psi);
    }

    private static List<IntPtr> FindPikPakWindowHandles() => FindAllVisiblePikPakWindows(400, 300);

    public static int ScorePikPakWindowCandidate(string? className, string? title, int width, int height, bool hasVisibleRenderWidget)
    {
        var score = 0;
        if (string.Equals(className, "Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase))
        {
            score += 1000;
        }
        if (!string.IsNullOrWhiteSpace(title) && title.Contains("PikPak", StringComparison.OrdinalIgnoreCase))
        {
            score += 500;
        }
        if (hasVisibleRenderWidget)
        {
            score += 200;
        }
        var areaBonus = (int)(((long)Math.Max(0, width) * Math.Max(0, height)) / 50000L);
        score += Math.Clamp(areaBonus, 0, 199);
        return score;
    }

    private static List<IntPtr> FindAllVisiblePikPakWindows(int minWidth, int minHeight)
    {
        var pids = new HashSet<int>();
        foreach (var proc in Process.GetProcessesByName("PikPak"))
        {
            pids.Add(proc.Id);
            proc.Dispose();
        }

        var scored = new List<(IntPtr Hwnd, int Score)>();
        if (pids.Count == 0) return new List<IntPtr>();

        EnumWindows((hwnd, lParam) =>
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pids.Contains((int)pid))
            {
                if (GetWindowRect(hwnd, out var r))
                {
                    var width = r.Right - r.Left;
                    var height = r.Bottom - r.Top;
                    if (width >= minWidth && height >= minHeight)
                    {
                        var clsSb = new StringBuilder(128);
                        _ = GetClassName(hwnd, clsSb, clsSb.Capacity);
                        var titleSb = new StringBuilder(256);
                        _ = GetWindowText(hwnd, titleSb, titleSb.Capacity);
                        var rw = FindRenderWidgetHwnd(hwnd);
                        var hasVisibleRw = rw != IntPtr.Zero && rw != hwnd && IsWindowVisible(rw);
                        var score = ScorePikPakWindowCandidate(clsSb.ToString(), titleSb.ToString(), width, height, hasVisibleRw);
                        scored.Add((hwnd, score));
                    }
                }
            }
            return true;
        }, IntPtr.Zero);

        return scored.OrderByDescending(x => x.Score).Select(x => x.Hwnd).ToList();
    }

    private static double GetDpiScale(IntPtr hwnd)
    {
        uint dpi = 96;
        try { dpi = GetDpiForWindow(hwnd); } catch { /* ignore */ }
        if (dpi == 0) dpi = 96;
        return dpi / 96.0;
    }

    private static void LogDiag(string message, bool reset = false)
    {
        try
        {
            var dir = ConfigService.ResolveDataDirectory();
            var path = Path.Combine(dir, "pikpak-auto.log");
            var line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}\r\n";
            if (reset)
            {
                try
                {
                    if (File.Exists(path) && new FileInfo(path).Length > 0)
                    {
                        File.Copy(path, Path.Combine(dir, "pikpak-auto.prev.log"), overwrite: true);
                    }
                }
                catch { /* ignore prev log backup errors */ }
                File.WriteAllText(path, line);
            }
            else
            {
                File.AppendAllText(path, line);
            }
        }
        catch
        {
            // Ignore diagnostic logging errors
        }
    }

    private static void BringWindowToFront(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        if (IsIconic(hwnd))
        {
            ShowWindow(hwnd, SW_RESTORE);
        }
        SetForegroundWindow(hwnd);
    }

    private static IntPtr FindRenderWidgetHwnd(IntPtr topHwnd)
    {
        if (topHwnd == IntPtr.Zero) return IntPtr.Zero;
        var bestVisible = IntPtr.Zero;
        long bestVisibleArea = 0;
        var fallbackAny = IntPtr.Zero;
        try
        {
            EnumChildWindows(topHwnd, (child, lParam) =>
            {
                var sb = new StringBuilder(64);
                _ = GetClassName(child, sb, sb.Capacity);
                if (string.Equals(sb.ToString(), "Chrome_RenderWidgetHostHWND", StringComparison.OrdinalIgnoreCase))
                {
                    if (fallbackAny == IntPtr.Zero)
                    {
                        fallbackAny = child;
                    }
                    if (IsWindowVisible(child) && GetWindowRect(child, out var cr))
                    {
                        var area = (long)Math.Max(0, cr.Right - cr.Left) * Math.Max(0, cr.Bottom - cr.Top);
                        if (area > bestVisibleArea)
                        {
                            bestVisibleArea = area;
                            bestVisible = child;
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            // Fall back to topHwnd
        }
        if (bestVisible != IntPtr.Zero) return bestVisible;
        return fallbackAny != IntPtr.Zero ? fallbackAny : topHwnd;
    }

    private static string DescribeWindowForDiag(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return $"hwnd=0x{hwnd.ToInt64():X} (invalid)";
        var cls = new StringBuilder(128);
        _ = GetClassName(hwnd, cls, cls.Capacity);
        var title = new StringBuilder(256);
        _ = GetWindowText(hwnd, title, title.Capacity);
        _ = GetWindowRect(hwnd, out var r);
        var rw = FindRenderWidgetHwnd(hwnd);
        var rwInfo = "none";
        if (rw != IntPtr.Zero && rw != hwnd && GetWindowRect(rw, out var rr))
        {
            rwInfo = $"0x{rw.ToInt64():X}({rr.Right - rr.Left}x{rr.Bottom - rr.Top},vis={IsWindowVisible(rw)})";
        }
        else if (rw == hwnd)
        {
            rwInfo = "topHwnd";
        }
        return $"hwnd=0x{hwnd.ToInt64():X} cls={cls} title='{title}' vis={IsWindowVisible(hwnd)} iconic={IsIconic(hwnd)} rect=({r.Left},{r.Top},{r.Right - r.Left}x{r.Bottom - r.Top}) render={rwInfo}";
    }

    private static string CollectVisibleUiaSample(IntPtr hwnd, int maxItems = 18)
    {
        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            if (root == null) return "(no UIA root)";
            var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<string>();
            for (var i = 0; i < all.Count && list.Count < maxItems; i++)
            {
                try
                {
                    var el = all[i];
                    if (!el.Current.IsEnabled || el.Current.IsOffscreen) continue;
                    var nm = (el.Current.Name ?? "").Trim();
                    if (string.IsNullOrEmpty(nm) || !seen.Add(nm)) continue;
                    list.Add(nm);
                }
                catch
                {
                    continue;
                }
            }
            return list.Count > 0 ? string.Join(" | ", list) : "(empty visible UIA)";
        }
        catch
        {
            return "(UIA sample failed)";
        }
    }

    private static void EnsureWindowReadyInBackground(IntPtr hwnd, IntPtr previousForeground = default)
    {
        if (hwnd == IntPtr.Zero) return;
        if (IsIconic(hwnd))
        {
            ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            _ = SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            Thread.Sleep(180);
        }
        KeepPikPakInBackground(hwnd, previousForeground);
    }

    private static void KeepPikPakInBackground(IntPtr hwnd, IntPtr previousForeground, bool restorePreviousForeground = false)
    {
        if (hwnd == IntPtr.Zero) return;
        if (GetForegroundWindow() == hwnd)
        {
            _ = SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            if (restorePreviousForeground &&
                previousForeground != IntPtr.Zero &&
                previousForeground != hwnd &&
                IsWindow(previousForeground))
            {
                _ = SetForegroundWindow(previousForeground);
            }
        }
    }

    private static IntPtr MakeLParam(int x, int y) => (IntPtr)((y << 16) | (x & 0xFFFF));

    private static void BackgroundClickScreenPoint(IntPtr topHwnd, int screenX, int screenY)
    {
        var target = FindRenderWidgetHwnd(topHwnd);
        var pt = new POINT { X = screenX, Y = screenY };
        if (!ScreenToClient(target, ref pt))
        {
            target = topHwnd;
            pt = new POINT { X = screenX, Y = screenY };
            _ = ScreenToClient(target, ref pt);
        }

        var lp = MakeLParam(pt.X, pt.Y);
        _ = PostMessage(target, WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
        Thread.Sleep(20);
        _ = PostMessage(target, WM_MOUSEMOVE, IntPtr.Zero, lp);
        Thread.Sleep(20);
        _ = PostMessage(target, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, lp);
        Thread.Sleep(25);
        _ = PostMessage(target, WM_LBUTTONUP, IntPtr.Zero, lp);
    }

    private static void BackgroundDoubleClickScreenPoint(IntPtr topHwnd, int screenX, int screenY)
    {
        var target = FindRenderWidgetHwnd(topHwnd);
        var pt = new POINT { X = screenX, Y = screenY };
        if (!ScreenToClient(target, ref pt))
        {
            target = topHwnd;
            pt = new POINT { X = screenX, Y = screenY };
            _ = ScreenToClient(target, ref pt);
        }

        var lp = MakeLParam(pt.X, pt.Y);
        _ = PostMessage(target, WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
        Thread.Sleep(20);
        _ = PostMessage(target, WM_MOUSEMOVE, IntPtr.Zero, lp);
        Thread.Sleep(20);
        _ = PostMessage(target, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, lp);
        Thread.Sleep(20);
        _ = PostMessage(target, WM_LBUTTONUP, IntPtr.Zero, lp);
        Thread.Sleep(30);
        _ = PostMessage(target, WM_LBUTTONDBLCLK, (IntPtr)MK_LBUTTON, lp);
        Thread.Sleep(20);
        _ = PostMessage(target, WM_LBUTTONUP, IntPtr.Zero, lp);
    }

    private static void BackgroundRightClickScreenPoint(IntPtr topHwnd, int screenX, int screenY)
    {
        var target = FindRenderWidgetHwnd(topHwnd);
        var pt = new POINT { X = screenX, Y = screenY };
        if (!ScreenToClient(target, ref pt))
        {
            target = topHwnd;
            pt = new POINT { X = screenX, Y = screenY };
            _ = ScreenToClient(target, ref pt);
        }

        var lp = MakeLParam(pt.X, pt.Y);
        _ = PostMessage(target, WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
        Thread.Sleep(20);
        _ = PostMessage(target, WM_MOUSEMOVE, IntPtr.Zero, lp);
        Thread.Sleep(20);
        _ = PostMessage(target, WM_RBUTTONDOWN, (IntPtr)MK_RBUTTON, lp);
        Thread.Sleep(30);
        _ = PostMessage(target, WM_RBUTTONUP, IntPtr.Zero, lp);
    }

    private static void BackgroundScrollAtScreenPoint(IntPtr topHwnd, int screenX, int screenY, int wheelDelta)
    {
        var target = FindRenderWidgetHwnd(topHwnd);
        var pt = new POINT { X = screenX, Y = screenY };
        if (!ScreenToClient(target, ref pt))
        {
            target = topHwnd;
            pt = new POINT { X = screenX, Y = screenY };
            _ = ScreenToClient(target, ref pt);
        }

        _ = PostMessage(target, WM_MOUSEMOVE, IntPtr.Zero, MakeLParam(pt.X, pt.Y));
        Thread.Sleep(20);
        // WM_MOUSEWHEEL requires SCREEN coordinates in lParam and signed wheel delta in high word of wParam
        var wParam = (IntPtr)unchecked((int)((uint)wheelDelta << 16));
        _ = PostMessage(target, WM_MOUSEWHEEL, wParam, MakeLParam(screenX, screenY));
    }

    private static async Task BackgroundTypeTextAsync(IntPtr topHwnd, string text, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(text)) return;
        var render = FindRenderWidgetHwnd(topHwnd);
        _ = PostMessage(render, WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
        await Task.Delay(280, ct).ConfigureAwait(false);

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var enterDownLp = (IntPtr)0x001C0001;
        var enterUpLp = (IntPtr)unchecked((int)0xC01C0001);

        for (var lineIdx = 0; lineIdx < lines.Length; lineIdx++)
        {
            ct.ThrowIfCancellationRequested();
            var line = lines[lineIdx];
            foreach (var ch in line)
            {
                _ = PostMessage(render, WM_CHAR, (IntPtr)ch, (IntPtr)1);
            }

            if (lineIdx < lines.Length - 1)
            {
                // Flush current line's WM_CHAR queue before pressing Enter so Chromium never splits a link mid-line
                await Task.Delay(65, ct).ConfigureAwait(false);
                _ = PostMessage(render, WM_KEYDOWN, (IntPtr)VK_RETURN, enterDownLp);
                _ = PostMessage(render, WM_KEYUP, (IntPtr)VK_RETURN, enterUpLp);
                await Task.Delay(65, ct).ConfigureAwait(false);
            }
        }
    }

    private static void BackgroundSendCtrlEnter(IntPtr topHwnd)
    {
        var render = FindRenderWidgetHwnd(topHwnd);
        _ = PostMessage(render, WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
        _ = PostMessage(render, WM_KEYDOWN, (IntPtr)VK_CONTROL, IntPtr.Zero);
        _ = PostMessage(render, WM_KEYDOWN, (IntPtr)VK_RETURN, IntPtr.Zero);
        _ = PostMessage(render, WM_KEYUP, (IntPtr)VK_RETURN, IntPtr.Zero);
        _ = PostMessage(render, WM_KEYUP, (IntPtr)VK_CONTROL, IntPtr.Zero);
    }

    private static void BackgroundSendKey(IntPtr topHwnd, ushort vk, uint scanCode, bool isExtended = false)
    {
        var render = FindRenderWidgetHwnd(topHwnd);
        var downMask = 1u | ((scanCode & 0xFFu) << 16) | (isExtended ? (1u << 24) : 0u);
        var upMask = downMask | 0xC0000000u;
        _ = PostMessage(render, WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
        _ = PostMessage(render, WM_KEYDOWN, (IntPtr)vk, (IntPtr)unchecked((int)downMask));
        Thread.Sleep(25);
        _ = PostMessage(render, WM_KEYUP, (IntPtr)vk, (IntPtr)unchecked((int)upMask));
    }

    public static string BuildBackgroundMagnetPayload(IEnumerable<DownloadTaskItem> tasks)
    {
        var lines = new List<string>();
        foreach (var task in tasks)
        {
            var hash = !string.IsNullOrWhiteSpace(task.InfoHash) && Regex.IsMatch(task.InfoHash.Trim(), @"^[a-fA-F0-9]{40}$")
                ? task.InfoHash.Trim().ToLowerInvariant()
                : TorrentMetadataParser.ExtractInfoHash(task.Magnet);

            if (!string.IsNullOrEmpty(hash))
            {
                lines.Add($"magnet:?xt=urn:btih:{hash}");
            }
            else if (!string.IsNullOrWhiteSpace(task.Magnet))
            {
                lines.Add(task.Magnet.Trim());
            }
        }
        return string.Join("\n", lines);
    }

    private static bool IsPikPakBlue(byte r, byte g, byte b) =>
        b >= 200 && r >= 10 && r <= 115 && g >= 65 && g <= 170 && (b - r) >= 100 && (b - g) >= 55;

    private sealed class BlueBand
    {
        public int MinY;
        public int MaxY;
        public long SumLeft;
        public long SumRight;
        public int RowCount;
        public int BluePixels;
        public double AvgLeft => SumLeft / (double)RowCount;
        public double AvgRight => SumRight / (double)RowCount;
    }

    /// <summary>
    /// Scans a top-down 32-bit BGRA buffer to locate PikPak's primary blue button (#306EFF), bridging centered white button text gaps.
    /// </summary>
    public static (int CenterX, int CenterY, int RectWidth, int RectHeight)? FindPikPakBlueButtonInBgra(
        byte[] bgra,
        int width,
        int height,
        int minX,
        int minY,
        int maxX,
        int maxY,
        double scale = 1.0,
        bool preferLowest = true)
    {
        if (bgra == null || width <= 0 || height <= 0 || bgra.Length < width * height * 4)
        {
            return null;
        }

        minX = Math.Clamp(minX, 0, width);
        maxX = Math.Clamp(maxX, 0, width);
        minY = Math.Clamp(minY, 0, height);
        maxY = Math.Clamp(maxY, 0, height);
        if (maxX <= minX || maxY <= minY) return null;

        var gapLimit = Math.Max(18, (int)Math.Round(34 * scale));
        var minSpanW = Math.Max(40, (int)Math.Round(64 * scale));
        var maxSpanW = (int)Math.Round(520 * scale);
        var xAlignTol = 16 * scale;

        var openBands = new List<BlueBand>();
        var allBands = new List<BlueBand>();

        for (var y = minY; y < maxY; y++)
        {
            var rowOffset = y * width * 4;
            var x = minX;
            while (x < maxX)
            {
                var idx = rowOffset + x * 4;
                if (!IsPikPakBlue(bgra[idx + 2], bgra[idx + 1], bgra[idx]))
                {
                    x++;
                    continue;
                }

                var spanStart = x;
                var lastBlueX = x;
                var blueCount = 1;
                var x2 = x + 1;
                while (x2 < maxX && (x2 - lastBlueX) <= gapLimit)
                {
                    var idx2 = rowOffset + x2 * 4;
                    if (IsPikPakBlue(bgra[idx2 + 2], bgra[idx2 + 1], bgra[idx2]))
                    {
                        lastBlueX = x2;
                        blueCount++;
                    }
                    x2++;
                }

                var spanEnd = lastBlueX;
                var spanW = spanEnd - spanStart + 1;
                x = lastBlueX + 1;

                if (spanW < minSpanW || spanW > maxSpanW) continue;
                if (blueCount / (double)spanW < 0.42) continue;

                BlueBand? matched = null;
                for (var b = openBands.Count - 1; b >= 0; b--)
                {
                    var cand = openBands[b];
                    if (y - cand.MaxY > 2)
                    {
                        openBands.RemoveAt(b);
                        continue;
                    }
                    if (Math.Abs(spanStart - cand.AvgLeft) <= xAlignTol &&
                        Math.Abs(spanEnd - cand.AvgRight) <= xAlignTol)
                    {
                        matched = cand;
                        break;
                    }
                }

                if (matched != null)
                {
                    matched.MaxY = y;
                    matched.SumLeft += spanStart;
                    matched.SumRight += spanEnd;
                    matched.RowCount++;
                    matched.BluePixels += blueCount;
                }
                else
                {
                    var nb = new BlueBand
                    {
                        MinY = y,
                        MaxY = y,
                        SumLeft = spanStart,
                        SumRight = spanEnd,
                        RowCount = 1,
                        BluePixels = blueCount
                    };
                    openBands.Add(nb);
                    allBands.Add(nb);
                }
            }
        }

        var minH = Math.Max(16, (int)Math.Round(22 * scale));
        var maxH = (int)Math.Round(78 * scale);
        var minW = Math.Max(40, (int)Math.Round(64 * scale));
        var maxW = (int)Math.Round(520 * scale);
        var verticalTieBand = (int)Math.Round(12 * scale);

        BlueBand? best = null;
        var bestCenterX = 0;
        var bestCenterY = 0;
        var bestRectW = 0;
        var bestRectH = 0;

        foreach (var band in allBands)
        {
            var rectW = (int)Math.Round(band.AvgRight - band.AvgLeft + 1);
            var rectH = band.MaxY - band.MinY + 1;
            if (rectW < minW || rectW > maxW || rectH < minH || rectH > maxH) continue;
            if (rectW < rectH * 1.4) continue;
            if (band.BluePixels / (double)(rectW * rectH) < 0.45) continue;

            var cx = (int)Math.Round((band.AvgLeft + band.AvgRight) / 2.0);
            var cy = (int)Math.Round((band.MinY + band.MaxY) / 2.0);

            if (best == null)
            {
                best = band;
                bestCenterX = cx;
                bestCenterY = cy;
                bestRectW = rectW;
                bestRectH = rectH;
                continue;
            }

            bool isBetter;
            if (preferLowest)
            {
                if (Math.Abs(cy - bestCenterY) <= verticalTieBand)
                {
                    isBetter = band.BluePixels > best.BluePixels;
                }
                else
                {
                    isBetter = cy > bestCenterY;
                }
            }
            else
            {
                isBetter = band.BluePixels > best.BluePixels;
            }

            if (isBetter)
            {
                best = band;
                bestCenterX = cx;
                bestCenterY = cy;
                bestRectW = rectW;
                bestRectH = rectH;
            }
        }

        return best != null ? (bestCenterX, bestCenterY, bestRectW, bestRectH) : null;
    }

    private static byte[]? CaptureWindowBgra(IntPtr hwnd, out RECT winRect, out int width, out int height)
    {
        winRect = default;
        width = 0;
        height = 0;
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out winRect))
        {
            return null;
        }

        width = winRect.Right - winRect.Left;
        height = winRect.Bottom - winRect.Top;
        if (width < 50 || height < 50)
        {
            return null;
        }

        var screenDc = IntPtr.Zero;
        var memDc = IntPtr.Zero;
        var hBmp = IntPtr.Zero;
        var oldObj = IntPtr.Zero;
        try
        {
            screenDc = GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) return null;

            memDc = CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero) return null;

            hBmp = CreateCompatibleBitmap(screenDc, width, height);
            if (hBmp == IntPtr.Zero) return null;

            oldObj = SelectObject(memDc, hBmp);
            if (!PrintWindow(hwnd, memDc, PW_RENDERFULLCONTENT) && !PrintWindow(hwnd, memDc, 0))
            {
                return null;
            }

            var bi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height, // Top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0
                }
            };

            var buf = new byte[width * height * 4];
            var lines = GetDIBits(memDc, hBmp, 0, (uint)height, buf, ref bi, DIB_RGB_COLORS);
            if (lines <= 0) return null;

            // Check for non-blank content; retry legacy PrintWindow(0) if DWM full-content returned blank
            var hasContent = false;
            var step = Math.Max(4, (buf.Length / 4000) & ~3);
            for (var p = 0; p + 2 < buf.Length; p += step)
            {
                if (buf[p] != 0 || buf[p + 1] != 0 || buf[p + 2] != 0)
                {
                    hasContent = true;
                    break;
                }
            }

            if (!hasContent && PrintWindow(hwnd, memDc, 0))
            {
                _ = GetDIBits(memDc, hBmp, 0, (uint)height, buf, ref bi, DIB_RGB_COLORS);
            }

            return buf;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero) SelectObject(memDc, oldObj);
            if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
            if (memDc != IntPtr.Zero) DeleteDC(memDc);
            if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static (int ScreenX, int ScreenY, int RectWidth, int RectHeight)? FindPikPakBlueButtonOnScreen(
        IntPtr hwnd,
        bool sidebarOnly)
    {
        uint dpi = 96;
        try { dpi = GetDpiForWindow(hwnd); } catch { /* ignore */ }
        if (dpi == 0) dpi = 96;
        var scale = dpi / 96.0;

        var bgra = CaptureWindowBgra(hwnd, out var winRect, out var width, out var height);
        if (bgra == null) return null;

        int minX, minY, maxX, maxY;
        bool preferLowest;
        if (sidebarOnly)
        {
            minX = 4;
            minY = (int)Math.Round(36 * scale);
            maxX = Math.Min(width, (int)Math.Round(220 * scale));
            maxY = Math.Min(height, (int)Math.Round(220 * scale));
            preferLowest = false;
        }
        else
        {
            minX = Math.Min(width, (int)Math.Round(190 * scale));
            minY = Math.Min(height, (int)Math.Round(110 * scale));
            maxX = Math.Max(minX, width - 4);
            maxY = Math.Max(minY, height - 4);
            preferLowest = true;
        }

        var hit = FindPikPakBlueButtonInBgra(bgra, width, height, minX, minY, maxX, maxY, scale, preferLowest);
        if (hit == null) return null;

        return (winRect.Left + hit.Value.CenterX, winRect.Top + hit.Value.CenterY, hit.Value.RectWidth, hit.Value.RectHeight);
    }

    private static async Task<(IntPtr Hwnd, bool WasFreshLaunchOrRestore)> EnsurePikPakRunningAsync(
        string exePath,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        var existing = FindPikPakWindowHandles();
        if (existing.Count > 0)
        {
            var wasIconic = IsIconic(existing[0]);
            EnsureWindowReadyInBackground(existing[0], previousForeground);
            if (wasIconic)
            {
                await Task.Delay(450, ct).ConfigureAwait(false);
            }
            LogDiag($"PikPak window already visible: {DescribeWindowForDiag(existing[0])}");
            return (existing[0], false);
        }

        if (!string.IsNullOrEmpty(exePath))
        {
            LaunchPikPakWithAccessibility(exePath);
        }

        IntPtr hwnd = IntPtr.Zero;
        for (int i = 0; i < 40; i++)
        {
            ct.ThrowIfCancellationRequested();
            var handles = FindPikPakWindowHandles();
            if (handles.Count > 0)
            {
                hwnd = handles[0];
                _ = SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                KeepPikPakInBackground(hwnd, previousForeground, restorePreviousForeground: true);
                await Task.Delay(700, ct).ConfigureAwait(false);
                KeepPikPakInBackground(hwnd, previousForeground, restorePreviousForeground: true);
                break;
            }
            await Task.Delay(250, ct).ConfigureAwait(false);
        }

        if (hwnd == IntPtr.Zero) return (IntPtr.Zero, false);

        // Wait until PikPak's Electron web UI finishes rendering its left sidebar and mounts its render widget silently
        for (var rPoll = 0; rPoll < 30; rPoll++)
        {
            ct.ThrowIfCancellationRequested();
            if (rPoll == 0 && FindRenderWidgetHwnd(hwnd) == hwnd)
            {
                _ = SendMessageTimeout(hwnd, WM_GETOBJECT, IntPtr.Zero, (IntPtr)UIA_ROOT_OBJECT_ID, SMTO_ABORTIFHUNG, 300, out _);
            }
            if (!IsUiaTreeAccessible(hwnd))
            {
                await TryEnableChromiumUiaAsync(hwnd, ct).ConfigureAwait(false);
            }

            if (GetWindowRect(hwnd, out var wr))
            {
                var sc = GetDpiScale(hwnd);
                var sidebarReady = FindUiaElementByName(
                    hwnd,
                    new[] { "云下载", "Cloud Download", "离线下载", "全部文件", "All Files", "最近保存", "Recent" },
                    (el, r) => r.Left < wr.Left + 260 * sc) != null;

                if (!sidebarReady)
                {
                    sidebarReady = FindPikPakBlueButtonOnScreen(hwnd, sidebarOnly: true) != null;
                }

                var renderMounted = FindRenderWidgetHwnd(hwnd) != hwnd || rPoll >= 4;
                if (sidebarReady && renderMounted)
                {
                    LogDiag($"PikPak UI ready after fresh launch/restore (poll {rPoll + 1}): {DescribeWindowForDiag(hwnd)}");
                    await Task.Delay(350, ct).ConfigureAwait(false);
                    return (hwnd, true);
                }
            }

            if (rPoll < 29)
            {
                await Task.Delay(400, ct).ConfigureAwait(false);
            }
        }

        LogDiag($"PikPak fresh window reached sidebar readiness timeout; continuing silently: {DescribeWindowForDiag(hwnd)}");
        return (hwnd, true);
    }

    private static bool IsUiaTreeAccessible(IntPtr hwnd)
    {
        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            if (root == null) return false;
            var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
            return all.Count > 8;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Wakes up Chromium's lazy Windows UIA tree in an already-running Electron window via WM_GETOBJECT.
    /// </summary>
    private static async Task<bool> TryEnableChromiumUiaAsync(IntPtr hwnd, CancellationToken ct)
    {
        if (hwnd == IntPtr.Zero) return false;
        if (IsUiaTreeAccessible(hwnd))
        {
            LogDiag("UIA tree already accessible.");
            return true;
        }

        var targets = new List<IntPtr> { hwnd };
        try
        {
            EnumChildWindows(hwnd, (child, lParam) =>
            {
                targets.Add(child);
                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            // Ignore EnumChildWindows failures
        }

        foreach (var target in targets)
        {
            try
            {
                _ = SendMessageTimeout(target, WM_GETOBJECT, IntPtr.Zero, (IntPtr)UIA_ROOT_OBJECT_ID, SMTO_ABORTIFHUNG, 400, out _);
                _ = SendMessageTimeout(target, WM_GETOBJECT, IntPtr.Zero, (IntPtr)OBJID_CLIENT, SMTO_ABORTIFHUNG, 400, out _);
                _ = AutomationElement.FromHandle(target)?.FindFirst(TreeScope.Children, System.Windows.Automation.Condition.TrueCondition);
            }
            catch
            {
                // Ignore individual child handle errors
            }
        }

        for (var i = 0; i < 4; i++)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(350, ct).ConfigureAwait(false);
            if (IsUiaTreeAccessible(hwnd))
            {
                LogDiag($"UIA tree woken up via WM_GETOBJECT (attempt {i + 1}, targets={targets.Count}).");
                return true;
            }
        }

        LogDiag($"UIA wake-up attempt failed (targets={targets.Count}).");
        return false;
    }

    private static AutomationElement? FindUiaElementByName(
        IntPtr hwnd,
        string[] exactOrContainsNames,
        Func<AutomationElement, Rect, bool>? filter = null)
    {
        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            if (root == null) return null;
            var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);

            AutomationElement? best = null;
            var bestRank = int.MaxValue;

            for (int i = 0; i < all.Count; i++)
            {
                try
                {
                    var el = all[i];
                    if (!el.Current.IsEnabled || el.Current.IsOffscreen) continue;
                    var name = (el.Current.Name ?? "").Trim();
                    if (string.IsNullOrEmpty(name)) continue;

                    var rect = el.Current.BoundingRectangle;
                    if (rect.IsEmpty || rect.Width < 6 || rect.Height < 6) continue;
                    if (filter != null && !filter(el, rect)) continue;

                    for (int rank = 0; rank < exactOrContainsNames.Length; rank++)
                    {
                        var target = exactOrContainsNames[rank];
                        if (string.Equals(name, target, StringComparison.OrdinalIgnoreCase) ||
                            name.Contains(target, StringComparison.OrdinalIgnoreCase))
                        {
                            var preferExact = string.Equals(name, target, StringComparison.OrdinalIgnoreCase) ? rank * 2 : rank * 2 + 1;
                            if (preferExact < bestRank)
                            {
                                bestRank = preferExact;
                                best = el;
                            }
                            break;
                        }
                    }
                }
                catch
                {
                    continue;
                }
            }
            return best;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryInvokeUiaElement(AutomationElement? el, int maxAncestorHops = 3)
    {
        if (el == null) return false;
        try
        {
            var cur = el;
            var walker = TreeWalker.ControlViewWalker;
            for (var hop = 0; hop <= maxAncestorHops && cur != null; hop++)
            {
                var ct = cur.Current.ControlType;
                if (hop > 0 && (ct == ControlType.Window || ct == ControlType.Pane || ct == ControlType.Document))
                {
                    break;
                }

                if (cur.TryGetCurrentPattern(InvokePattern.Pattern, out var invPat) && invPat is InvokePattern inv)
                {
                    inv.Invoke();
                    return true;
                }

                if (cur.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var selPat) && selPat is SelectionItemPattern sip)
                {
                    sip.Select();
                    return true;
                }

                cur = walker.GetParent(cur);
            }
        }
        catch
        {
            // Ignore transient UIA invoke errors
        }
        return false;
    }

    private static bool InvokeOrClickElement(IntPtr topHwnd, AutomationElement el, bool doubleClick = false)
    {
        try
        {
            var rect = el.Current.BoundingRectangle;
            if (!rect.IsEmpty && rect.Width > 2 && rect.Height > 2)
            {
                var cx = (int)Math.Round(rect.Left + rect.Width / 2.0);
                var cy = (int)Math.Round(rect.Top + rect.Height / 2.0);
                if (doubleClick) BackgroundDoubleClickScreenPoint(topHwnd, cx, cy);
                else BackgroundClickScreenPoint(topHwnd, cx, cy);
                return true;
            }

            if (!doubleClick && el.TryGetCurrentPattern(InvokePattern.Pattern, out var pat) && pat is InvokePattern inv)
            {
                inv.Invoke();
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public static List<string> ExtractMatchTokens(string? title)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(title)) return result;

        var parts = Regex.Split(title, @"[\[\]（）()【】\u2605/|_\s,，。：:]+");
        foreach (var raw in parts)
        {
            var tok = raw.Trim();
            if (tok.Length < 2) continue;
            if (StopTokens.Contains(tok)) continue;
            if (Regex.IsMatch(tok, @"^\d{1,3}[-~～]\d{1,3}$")) continue;
            if (Regex.IsMatch(tok, @"^\d+$") && tok.Length <= 2) continue;
            if (!result.Contains(tok, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(tok);
            }
        }
        return result;
    }

    public static bool IsRecentTimestampText(string? text, DateTime now, double maxMinutes = 6.0)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();

        if (s.Contains("刚刚", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("秒前", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("just now", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("sec ago", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var minsMatch = Regex.Match(s, @"(\d+)\s*(?:分钟前|min(?:ute)?s?\s*ago)", RegexOptions.IgnoreCase);
        if (minsMatch.Success && int.TryParse(minsMatch.Groups[1].Value, out var mins))
        {
            return mins >= 0 && mins <= maxMinutes;
        }

        var dtMatch = Regex.Match(s, @"(\d{4})[-/](\d{1,2})[-/](\d{1,2})\s+(\d{1,2}):(\d{2})");
        if (dtMatch.Success &&
            int.TryParse(dtMatch.Groups[1].Value, out var year) &&
            int.TryParse(dtMatch.Groups[2].Value, out var month) &&
            int.TryParse(dtMatch.Groups[3].Value, out var day) &&
            int.TryParse(dtMatch.Groups[4].Value, out var hour) &&
            int.TryParse(dtMatch.Groups[5].Value, out var minute))
        {
            try
            {
                var parsed = new DateTime(year, month, day, hour, minute, 0);
                return Math.Abs((now - parsed).TotalMinutes) <= maxMinutes;
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    private static bool LooksLikeTimestampText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        if (s.Contains("刚刚", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("秒前", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("just now", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("sec ago", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (Regex.IsMatch(s, @"(?:\d+\s*(?:分钟前|小时前|天前)|\b\d+\s*(?:min(?:ute)?s?|hours?|days?)\s*ago\b)", RegexOptions.IgnoreCase))
        {
            return true;
        }

        return Regex.IsMatch(s, @"\d{4}[-/]\d{1,2}[-/]\d{1,2}\s+\d{1,2}:\d{2}");
    }

    /// <summary>
    /// Strict timestamp check: only passes items saved at or after submitStartTime (with 0.5-minute tolerance for relative labels).
    /// </summary>
    public static bool IsSavedAtOrAfter(string? text, DateTime submitStartTime, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();

        if (s.Contains("刚刚", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("秒前", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("just now", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("sec ago", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var minsMatch = Regex.Match(s, @"(\d+)\s*(?:分钟前|min(?:ute)?s?\s*ago)", RegexOptions.IgnoreCase);
        if (minsMatch.Success && int.TryParse(minsMatch.Groups[1].Value, out var mins))
        {
            var elapsedMins = Math.Max(0.0, (now - submitStartTime).TotalMinutes);
            return mins >= 0 && mins <= elapsedMins + 0.5;
        }

        var hoursMatch = Regex.Match(s, @"(\d+)\s*(?:小时前|hours?\s*ago)", RegexOptions.IgnoreCase);
        if (hoursMatch.Success && int.TryParse(hoursMatch.Groups[1].Value, out var hours))
        {
            var elapsedMins = Math.Max(0.0, (now - submitStartTime).TotalMinutes);
            return hours >= 1 && hours * 60 <= elapsedMins + 35.0;
        }

        var dtMatch = Regex.Match(s, @"(\d{4})[-/](\d{1,2})[-/](\d{1,2})\s+(\d{1,2}):(\d{2})");
        if (dtMatch.Success &&
            int.TryParse(dtMatch.Groups[1].Value, out var year) &&
            int.TryParse(dtMatch.Groups[2].Value, out var month) &&
            int.TryParse(dtMatch.Groups[3].Value, out var day) &&
            int.TryParse(dtMatch.Groups[4].Value, out var hour) &&
            int.TryParse(dtMatch.Groups[5].Value, out var minute))
        {
            try
            {
                var parsed = new DateTime(year, month, day, hour, minute, 0);
                var submitFloor = new DateTime(
                    submitStartTime.Year,
                    submitStartTime.Month,
                    submitStartTime.Day,
                    submitStartTime.Hour,
                    submitStartTime.Minute,
                    0);
                return parsed >= submitFloor && parsed <= now.AddMinutes(2);
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    public static bool MatchesPikPakItemName(string? pikPakLabel, DownloadTaskItem task)
    {
        if (string.IsNullOrWhiteSpace(pikPakLabel)) return false;
        var label = pikPakLabel.Trim();
        var tokens = ExtractMatchTokens(task.Title);
        if (tokens.Count == 0 && string.IsNullOrWhiteSpace(task.AnimeFolderName)) return false;

        var hitCount = tokens.Count(t => label.Contains(t, StringComparison.OrdinalIgnoreCase));
        if (hitCount < Math.Min(2, tokens.Count) && !string.IsNullOrWhiteSpace(task.AnimeFolderName))
        {
            foreach (var ft in ExtractMatchTokens(task.AnimeFolderName))
            {
                if (!tokens.Contains(ft, StringComparer.OrdinalIgnoreCase))
                {
                    tokens.Add(ft);
                }
            }
            hitCount = tokens.Count(t => label.Contains(t, StringComparison.OrdinalIgnoreCase));
        }

        if (tokens.Count == 0 || hitCount < Math.Min(2, tokens.Count))
        {
            return false;
        }

        // If task targets a specific single episode (e.g. EP 12), ensure another episode number doesn't false-match
        if (!string.IsNullOrEmpty(task.EpisodeDisplay) && task.EpisodeDisplay.StartsWith("EP ", StringComparison.OrdinalIgnoreCase))
        {
            var epNum = task.EpisodeDisplay.Substring(3).Trim();
            if (Regex.IsMatch(label, @"(?:-\s*|EP\s*|第)(\d{1,3})\b", RegexOptions.IgnoreCase))
            {
                var epInLabel = Regex.Match(label, @"(?:-\s*|EP\s*|第)(\d{1,3})\b", RegexOptions.IgnoreCase).Groups[1].Value;
                if (!string.Equals(epInLabel.TrimStart('0'), epNum.TrimStart('0'), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        return true;
    }

    public static bool HasConflictingEpisodeNumber(string? pikPakLabel, DownloadTaskItem? task)
    {
        if (string.IsNullOrWhiteSpace(pikPakLabel) || task == null || IsBatchCollectionTask(task))
        {
            return false;
        }
        var ep = (task.EpisodeDisplay ?? "").Trim();
        if (!ep.StartsWith("EP ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        var taskEp = ep.Substring(3).Trim();
        if (!Regex.IsMatch(taskEp, @"^\d{1,3}$"))
        {
            return false;
        }
        var m = Regex.Match(pikPakLabel.Trim(), @"(?:-\s*|EP\s*|第)(\d{1,3})\b", RegexOptions.IgnoreCase);
        if (!m.Success)
        {
            return false;
        }
        return !string.Equals(m.Groups[1].Value.TrimStart('0'), taskEp.TrimStart('0'), StringComparison.OrdinalIgnoreCase);
    }

    public static (bool Ready, string Reason) EvaluateCloudSaveReadiness(
        int freshUniqueCount,
        int expectedTaskCount,
        bool hasBatchTasks,
        int consecutiveStablePolls,
        double elapsedSeconds,
        double maxWaitSeconds)
    {
        if (expectedTaskCount <= 0)
        {
            return (true, "无预期任务");
        }
        if (freshUniqueCount >= expectedTaskCount && consecutiveStablePolls >= 2)
        {
            return (true, hasBatchTasks
                ? $"合集云端保存完成且列表稳定 ({freshUniqueCount} 项)"
                : $"全部 {freshUniqueCount}/{expectedTaskCount} 项已保存且列表稳定");
        }
        if (freshUniqueCount > 0 && elapsedSeconds >= maxWaitSeconds && consecutiveStablePolls >= 2)
        {
            return (true, $"等待已达上限，当前 {freshUniqueCount}/{expectedTaskCount} 项已稳定");
        }
        if (elapsedSeconds >= maxWaitSeconds + 10)
        {
            return (true, $"云端保存等待超时 ({freshUniqueCount}/{expectedTaskCount})");
        }
        return (false, hasBatchTasks
            ? $"合集云端保存中 ({freshUniqueCount} 项，稳定 {consecutiveStablePolls}/2)"
            : $"云端保存中 ({freshUniqueCount}/{expectedTaskCount}，稳定 {consecutiveStablePolls}/2)");
    }

    private static readonly string[] ForbiddenDownloadKeywords =
    {
        "My Pack", "已选", "全选", "取消选择", "下载到设备", "下载到本地",
        "删除", "移动", "复制", "重命名", "分享", "创建文件夹", "新建文件夹",
        "上传", "云下载", "全部文件", "最近保存", "回收站", "播放历史", "已加星标",
        "按时间", "按名称", "排序", "刷新", "搜索", "筛选"
    };

    /// <summary>
    /// Rejects PikPak UI chrome, toolbars, system folders (e.g. My Pack), and size/count labels so only real saved files are downloaded.
    /// </summary>
    public static bool IsForbiddenDownloadLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return true;
        var s = label.Trim();
        if (s.Length < 5) return true;
        if (GenericUiLabels.Contains(s)) return true;
        if (ForbiddenDownloadKeywords.Any(k => s.Contains(k, StringComparison.OrdinalIgnoreCase))) return true;
        if (Regex.IsMatch(s, @"^\d+(?:\.\d+)?\s*[KMGT]?B\b", RegexOptions.IgnoreCase)) return true;
        if (Regex.IsMatch(s, @"^\d+\s*(?:个文件|项|条)$")) return true;
        return false;
    }

    private static HashSet<string> CaptureContentItemNames(IntPtr hwnd)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!GetWindowRect(hwnd, out var winRect)) return names;
            var scale = GetDpiScale(hwnd);
            var root = AutomationElement.FromHandle(hwnd);
            if (root == null) return names;

            var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
            for (var i = 0; i < all.Count; i++)
            {
                try
                {
                    var el = all[i];
                    if (!el.Current.IsEnabled || el.Current.IsOffscreen) continue;
                    var nm = (el.Current.Name ?? "").Trim();
                    if (IsForbiddenDownloadLabel(nm)) continue;
                    var r = el.Current.BoundingRectangle;
                    if (r.IsEmpty || r.Left < winRect.Left + 185 * scale || r.Top < winRect.Top + 150 * scale || r.Width < 30 * scale) continue;
                    names.Add(nm);
                }
                catch
                {
                    continue;
                }
            }
        }
        catch
        {
            // Ignore snapshot errors
        }
        return names;
    }

    private static readonly HashSet<string> SafeStartupDismissLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "我知道了", "暂不", "以后再说", "稍后再说", "跳过", "不再提示", "下次再说",
        "Got it", "Maybe later", "Skip", "Not now"
    };

    public static bool IsSafeStartupDismissLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return false;
        return SafeStartupDismissLabels.Contains(label.Trim());
    }

    public static bool IsFolderSelectorTitleText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        return s.Contains("选择文件夹", StringComparison.OrdinalIgnoreCase) ||
               s.Contains("Select Folder", StringComparison.OrdinalIgnoreCase) ||
               s.Contains("选择保存位置", StringComparison.OrdinalIgnoreCase) ||
               s.Contains("选择目标文件夹", StringComparison.OrdinalIgnoreCase) ||
               s.Contains("选择保存路径", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsConfirmButtonBelowTextarea(double buttonTop, double textareaBottom, double scale)
    {
        if (textareaBottom <= 0) return true;
        var s = scale > 0 ? scale : 1.0;
        return buttonTop >= textareaBottom - 12.0 * s;
    }

    private static async Task<bool> ClickSidebarCloudDownloadAsync(
        IntPtr hwnd,
        IntPtr previousForeground,
        CancellationToken ct,
        bool tryUiaInvokeFirst = true)
    {
        EnsureWindowReadyInBackground(hwnd, previousForeground);
        GetWindowRect(hwnd, out var winRect);
        var scale = GetDpiScale(hwnd);
        var renderHwnd = FindRenderWidgetHwnd(hwnd);

        var btn = FindUiaElementByName(
            hwnd,
            new[] { "云下载", "Cloud Download", "离线下载" },
            (el, r) => r.Left < winRect.Left + 260 * scale && r.Top < winRect.Top + 260 * scale);

        if (btn != null && tryUiaInvokeFirst && TryInvokeUiaElement(btn))
        {
            KeepPikPakInBackground(hwnd, previousForeground);
            LogDiag($"Triggered sidebar '云下载' via UIA InvokePattern (render=0x{renderHwnd.ToInt64():X}).");
            await Task.Delay(350, ct).ConfigureAwait(false);
            return true;
        }

        if (btn != null && InvokeOrClickElement(hwnd, btn))
        {
            KeepPikPakInBackground(hwnd, previousForeground);
            Rect btnRect = Rect.Empty;
            try { btnRect = btn.Current.BoundingRectangle; } catch { btnRect = Rect.Empty; }
            LogDiag($"Triggered sidebar '云下载' via UIA BackgroundClick at ({btnRect.Left + btnRect.Width / 2.0:F0},{btnRect.Top + btnRect.Height / 2.0:F0}) render=0x{renderHwnd.ToInt64():X}.");
            await Task.Delay(700, ct).ConfigureAwait(false);
            return true;
        }

        // Visual PikPak-blue button detection in left sidebar via background PrintWindow
        var blueSidebar = FindPikPakBlueButtonOnScreen(hwnd, sidebarOnly: true);
        if (blueSidebar != null)
        {
            BackgroundClickScreenPoint(hwnd, blueSidebar.Value.ScreenX, blueSidebar.Value.ScreenY);
            KeepPikPakInBackground(hwnd, previousForeground);
            LogDiag($"Triggered sidebar '云下载' via BlueSidebar visual scan at ({blueSidebar.Value.ScreenX},{blueSidebar.Value.ScreenY}) render=0x{renderHwnd.ToInt64():X}.");
            await Task.Delay(750, ct).ConfigureAwait(false);
            return true;
        }

        // DPI-scaled coordinate fallback for the prominent blue "云下载" button at top-left sidebar
        var fallbackX = (int)Math.Round(winRect.Left + 76 * scale);
        var fallbackY = (int)Math.Round(winRect.Top + 108 * scale);
        BackgroundClickScreenPoint(hwnd, fallbackX, fallbackY);
        KeepPikPakInBackground(hwnd, previousForeground);
        LogDiag($"Triggered sidebar '云下载' via coordinate fallback at ({fallbackX},{fallbackY}) render=0x{renderHwnd.ToInt64():X}.");
        await Task.Delay(750, ct).ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Normalizes the user-configured PikPak cloud download folder name (empty string means PikPak default folder).
    /// </summary>
    public static string NormalizeCloudFolderName(string? folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName)) return "";
        return folderName.Trim().Trim('/', '\\').Trim();
    }

    public static bool IsFolderAlreadySelectedOnSaveRow(
        Rect modifyRect,
        IEnumerable<(string Name, Rect Rect)> labels,
        string targetFolder,
        double scale)
    {
        if (modifyRect.IsEmpty || string.IsNullOrWhiteSpace(targetFolder) || labels == null)
        {
            return false;
        }

        var target = NormalizeCloudFolderName(targetFolder);
        if (string.IsNullOrEmpty(target))
        {
            return false;
        }

        var s = scale > 0 ? scale : 1.0;
        var modifyCenterY = modifyRect.Top + modifyRect.Height / 2.0;
        var matchedTarget = false;

        foreach (var (rawName, r) in labels)
        {
            if (string.IsNullOrWhiteSpace(rawName) || r.IsEmpty) continue;
            if (r.Height > 48 * s) continue;

            var labelCenterY = r.Top + r.Height / 2.0;
            if (Math.Abs(labelCenterY - modifyCenterY) > 24 * s) continue;
            if (r.Right > modifyRect.Left + 24 * s) continue;
            if (r.Left < modifyRect.Left - 420 * s) continue;

            var nm = rawName.Trim();
            if (nm.Contains("默认文件夹", StringComparison.OrdinalIgnoreCase) ||
                nm.Contains("Default folder", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.Equals(nm, target, StringComparison.OrdinalIgnoreCase) ||
                nm.EndsWith("/" + target, StringComparison.OrdinalIgnoreCase) ||
                nm.EndsWith("\\" + target, StringComparison.OrdinalIgnoreCase))
            {
                matchedTarget = true;
            }
        }

        return matchedTarget;
    }

    private static List<(string Name, Rect Rect)> CollectVisibleLabeledElements(IntPtr hwnd, RECT winRect, double scale)
    {
        var results = new List<(string Name, Rect Rect)>();
        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            if (root == null) return results;

            var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
            for (int i = 0; i < all.Count; i++)
            {
                try
                {
                    var el = all[i];
                    if (!el.Current.IsEnabled || el.Current.IsOffscreen) continue;
                    var nm = (el.Current.Name ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(nm)) continue;
                    var r = el.Current.BoundingRectangle;
                    if (r.IsEmpty || r.Left < winRect.Left + 160 * scale || r.Top < winRect.Top + 85 * scale) continue;
                    results.Add((nm, r));
                }
                catch
                {
                    continue;
                }
            }
        }
        catch
        {
            // Ignore transient UIA failures while page redraws
        }
        return results;
    }

    private static async Task<bool> SelectCloudDownloadFolderInDialogAsync(
        IntPtr hwnd,
        string folderName,
        Rect textareaRect,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(folderName)) return true;

        GetWindowRect(hwnd, out var winRect);
        var scale = GetDpiScale(hwnd);

        bool IsFolderSelectorVisible(RECT wr)
        {
            var texts = CollectVisibleContentTexts(hwnd, wr, scale);
            return texts.Any(IsFolderSelectorTitleText);
        }

        AutomationElement? FindModifyButton(RECT wr, Rect taRect)
        {
            var centerX = (wr.Left + wr.Right) / 2.0;
            return FindUiaElementByName(
                hwnd,
                new[] { "修改", "Modify", "Change" },
                (el, r) =>
                {
                    var nm = (el.Current.Name ?? "").Trim();
                    if (!string.Equals(nm, "修改", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(nm, "Modify", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(nm, "Change", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                    if (r.Width > 140 * scale || r.Height > 50 * scale) return false;
                    if (!taRect.IsEmpty)
                    {
                        return r.Top >= taRect.Bottom - 10 * scale &&
                               r.Top <= taRect.Bottom + 180 * scale &&
                               r.Left >= taRect.Left - 30 * scale &&
                               r.Right <= taRect.Right + 40 * scale;
                    }
                    return r.Left >= centerX - 340 * scale &&
                           r.Right <= centerX + 340 * scale &&
                           r.Top >= wr.Top + 160 * scale;
                });
        }

        (double ModalLeft, double ModalRight, double ListTop, double ListBottom, Rect TitleRect) GetFolderSelectorBounds(RECT wr)
        {
            var centerX = (wr.Left + wr.Right) / 2.0;
            var modalLeft = centerX - 340 * scale;
            var modalRight = centerX + 340 * scale;

            var titleEl = FindUiaElementByName(
                hwnd,
                new[] { "选择文件夹", "Select Folder", "选择保存位置", "选择目标文件夹", "选择保存路径" },
                (el, r) =>
                {
                    var nm = (el.Current.Name ?? "").Trim();
                    if (!IsFolderSelectorTitleText(nm))
                    {
                        return false;
                    }
                    return r.Left >= modalLeft && r.Right <= modalRight && r.Height <= 60 * scale;
                });

            var titleRect = Rect.Empty;
            if (titleEl != null)
            {
                try { titleRect = titleEl.Current.BoundingRectangle; } catch { titleRect = Rect.Empty; }
            }

            var minCrumbTop = !titleRect.IsEmpty ? titleRect.Bottom - 4 * scale : wr.Top + 120 * scale;
            var maxCrumbTop = !titleRect.IsEmpty ? titleRect.Bottom + 90 * scale : wr.Top + 260 * scale;
            var crumbEl = FindUiaElementByName(
                hwnd,
                new[] { "全部文件", "My Files" },
                (el, r) => r.Left >= modalLeft &&
                           r.Right <= modalRight &&
                           r.Top >= minCrumbTop &&
                           r.Top <= maxCrumbTop &&
                           r.Height <= 48 * scale);

            var crumbRect = Rect.Empty;
            if (crumbEl != null)
            {
                try { crumbRect = crumbEl.Current.BoundingRectangle; } catch { crumbRect = Rect.Empty; }
            }

            var minFooterTop = !titleRect.IsEmpty ? titleRect.Bottom + 80 * scale : wr.Top + 260 * scale;
            var footerAnchor = FindUiaElementByName(
                hwnd,
                new[] { "新建文件夹", "创建文件夹", "Create Folder", "New Folder", "确定", "Confirm", "OK", "取消", "Cancel" },
                (el, r) => r.Left >= modalLeft &&
                           r.Right <= modalRight &&
                           r.Top >= minFooterTop &&
                           r.Height <= 56 * scale);

            double footerTop = -1;
            if (footerAnchor != null)
            {
                try
                {
                    var fr = footerAnchor.Current.BoundingRectangle;
                    if (!fr.IsEmpty) footerTop = fr.Top;
                }
                catch
                {
                    footerTop = -1;
                }
            }

            var listTop = !crumbRect.IsEmpty
                ? crumbRect.Bottom + 2 * scale
                : !titleRect.IsEmpty
                    ? titleRect.Bottom + 32 * scale
                    : wr.Top + 210 * scale;
            var listBottom = footerTop > 0 ? footerTop - 8 * scale : wr.Bottom - 90 * scale;

            return (modalLeft, modalRight, listTop, listBottom, titleRect);
        }

        AutomationElement? FindTargetFolderElement(RECT wr)
        {
            var bounds = GetFolderSelectorBounds(wr);
            return FindUiaElementByName(
                hwnd,
                new[] { folderName },
                (el, r) =>
                {
                    var nm = (el.Current.Name ?? "").Trim();
                    if (!string.Equals(nm, folderName, StringComparison.OrdinalIgnoreCase)) return false;
                    return r.Left >= bounds.ModalLeft &&
                           r.Right <= bounds.ModalRight &&
                           r.Top >= bounds.ListTop &&
                           r.Bottom <= bounds.ListBottom &&
                           r.Height <= 72 * scale;
                });
        }

        var modifyBtn = FindModifyButton(winRect, textareaRect);

        // Strict fast path: only skip if target folder sits directly left of "修改" on the save row (never match background page)
        if (!IsFolderSelectorVisible(winRect) && modifyBtn != null)
        {
            Rect modifyRect = Rect.Empty;
            try { modifyRect = modifyBtn.Current.BoundingRectangle; } catch { modifyRect = Rect.Empty; }
            var labels = CollectVisibleLabeledElements(hwnd, winRect, scale);
            if (IsFolderAlreadySelectedOnSaveRow(modifyRect, labels, folderName, scale))
            {
                LogDiag($"Cloud download save row beside '修改' ({modifyRect.Left:F0},{modifyRect.Top:F0}) already shows '{folderName}'; skipping modify step.");
                return true;
            }
        }

        if (!IsFolderSelectorVisible(winRect))
        {
            if (modifyBtn == null)
            {
                LogDiag($"Could not find '修改' button in cloud download dialog for folder '{folderName}'.");
                return false;
            }

            var invokedModify = TryInvokeUiaElement(modifyBtn);
            if (!invokedModify && !InvokeOrClickElement(hwnd, modifyBtn))
            {
                LogDiag($"Failed to click or invoke '修改' button for folder '{folderName}'.");
                return false;
            }

            KeepPikPakInBackground(hwnd, previousForeground);
            LogDiag($"Triggered '修改' save-location button (uiaInvoke={invokedModify}); waiting for FolderSelector for '{folderName}'.");

            var selectorOpened = false;
            for (var waitOpen = 0; waitOpen < 5; waitOpen++)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(300, ct).ConfigureAwait(false);
                GetWindowRect(hwnd, out winRect);
                if (IsFolderSelectorVisible(winRect) || !GetFolderSelectorBounds(winRect).TitleRect.IsEmpty)
                {
                    selectorOpened = true;
                    break;
                }
            }

            if (!selectorOpened)
            {
                LogDiag($"FolderSelector did not open after first '修改' trigger; UIA=[{CollectVisibleUiaSample(hwnd)}]; retrying silently.");
                GetWindowRect(hwnd, out winRect);
                modifyBtn = FindModifyButton(winRect, textareaRect);
                if (modifyBtn != null)
                {
                    if (!InvokeOrClickElement(hwnd, modifyBtn))
                    {
                        _ = TryInvokeUiaElement(modifyBtn);
                    }
                    KeepPikPakInBackground(hwnd, previousForeground);
                }

                for (var waitSilentRetry = 0; waitSilentRetry < 5; waitSilentRetry++)
                {
                    ct.ThrowIfCancellationRequested();
                    await Task.Delay(300, ct).ConfigureAwait(false);
                    GetWindowRect(hwnd, out winRect);
                    if (IsFolderSelectorVisible(winRect) || !GetFolderSelectorBounds(winRect).TitleRect.IsEmpty)
                    {
                        selectorOpened = true;
                        break;
                    }
                }
            }

            if (!selectorOpened)
            {
                LogDiag($"FolderSelector still did not open after silent retries for '{folderName}'; aborting folder selection.");
                return false;
            }
        }

        LogDiag($"FolderSelector visible; UIA=[{CollectVisibleUiaSample(hwnd)}]");

        // Wait for centered FolderSelector title element to stabilize
        for (var waitSel = 0; waitSel < 4; waitSel++)
        {
            ct.ThrowIfCancellationRequested();
            GetWindowRect(hwnd, out winRect);
            var b = GetFolderSelectorBounds(winRect);
            if (!b.TitleRect.IsEmpty) break;
            if (waitSel < 3)
            {
                await Task.Delay(250, ct).ConfigureAwait(false);
            }
        }

        AutomationElement? folderEl = null;
        for (var poll = 0; poll < 8 && folderEl == null; poll++)
        {
            ct.ThrowIfCancellationRequested();
            GetWindowRect(hwnd, out winRect);
            folderEl = FindTargetFolderElement(winRect);

            if (folderEl == null && poll == 2)
            {
                var bounds = GetFolderSelectorBounds(winRect);
                var rootCrumb = FindUiaElementByName(
                    hwnd,
                    new[] { "全部文件", "My Files" },
                    (el, r) => r.Left >= bounds.ModalLeft &&
                               r.Right <= bounds.ModalRight &&
                               r.Top < bounds.ListTop + 16 * scale &&
                               r.Height <= 48 * scale);
                if (rootCrumb != null && (TryInvokeUiaElement(rootCrumb) || InvokeOrClickElement(hwnd, rootCrumb)))
                {
                    KeepPikPakInBackground(hwnd, previousForeground);
                    LogDiag("Clicked '全部文件' root breadcrumb inside FolderSelector.");
                    await Task.Delay(600, ct).ConfigureAwait(false);
                    continue;
                }
            }

            if (folderEl == null && poll < 7)
            {
                await Task.Delay(450, ct).ConfigureAwait(false);
            }
        }

        // Create target folder if not present in FolderSelector
        if (folderEl == null)
        {
            GetWindowRect(hwnd, out winRect);
            var bounds = GetFolderSelectorBounds(winRect);
            var newFolderBtn = FindUiaElementByName(
                hwnd,
                new[] { "新建文件夹", "创建文件夹", "Create Folder", "New Folder" },
                (el, r) => r.Left >= bounds.ModalLeft &&
                           r.Right <= bounds.ModalRight &&
                           r.Top >= bounds.ListBottom - 12 * scale);

            if (newFolderBtn != null && (TryInvokeUiaElement(newFolderBtn) || InvokeOrClickElement(hwnd, newFolderBtn)))
            {
                KeepPikPakInBackground(hwnd, previousForeground);
                LogDiag($"Folder '{folderName}' not found in FolderSelector; clicked '新建文件夹' to create it.");
                await Task.Delay(450, ct).ConfigureAwait(false);
                await BackgroundTypeTextAsync(hwnd, folderName, ct).ConfigureAwait(false);
                await Task.Delay(200, ct).ConfigureAwait(false);
                BackgroundSendKey(hwnd, VK_RETURN, 0x1C);
                KeepPikPakInBackground(hwnd, previousForeground);
                await Task.Delay(1000, ct).ConfigureAwait(false);

                GetWindowRect(hwnd, out winRect);
                folderEl = FindTargetFolderElement(winRect);
            }
        }

        if (folderEl == null)
        {
            LogDiag($"Target folder '{folderName}' could not be located or created in FolderSelector; closing selector.");
            if (IsFolderSelectorVisible(winRect))
            {
                await DismissModalCancelOrEscapeAsync(hwnd, winRect, scale, previousForeground, ct).ConfigureAwait(false);
            }
            return false;
        }

        Rect folderRectBefore = Rect.Empty;
        try { folderRectBefore = folderEl.Current.BoundingRectangle; } catch { folderRectBefore = Rect.Empty; }
        LogDiag($"Located target folder '{folderName}' inside FolderSelector at ({folderRectBefore.Left:F0},{folderRectBefore.Top:F0},{folderRectBefore.Width:F0}x{folderRectBefore.Height:F0}).");

        // Double-click to enter the folder as required by PikPak's FolderSelector (onDblclick)
        InvokeOrClickElement(hwnd, folderEl, doubleClick: true);
        KeepPikPakInBackground(hwnd, previousForeground);
        LogDiag($"Double-clicked folder '{folderName}' in FolderSelector to enter it.");
        await Task.Delay(800, ct).ConfigureAwait(false);

        // Verify double-click actually entered the folder; retry silently in background if the exact same list row is still unentered
        GetWindowRect(hwnd, out winRect);
        if (!folderRectBefore.IsEmpty)
        {
            var stillAtRow = FindTargetFolderElement(winRect);
            if (stillAtRow != null)
            {
                Rect afterRect = Rect.Empty;
                try { afterRect = stillAtRow.Current.BoundingRectangle; } catch { afterRect = Rect.Empty; }
                if (!afterRect.IsEmpty && Math.Abs(afterRect.Top - folderRectBefore.Top) <= 12 * scale)
                {
                    LogDiag($"Folder row '{folderName}' still at Y={afterRect.Top:F0} after first double-click; retrying double-click + Return silently.");
                    _ = InvokeOrClickElement(hwnd, stillAtRow, doubleClick: true);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(350, ct).ConfigureAwait(false);
                    GetWindowRect(hwnd, out winRect);
                    var stillCheck = FindTargetFolderElement(winRect);
                    if (stillCheck != null)
                    {
                        _ = InvokeOrClickElement(hwnd, stillCheck, doubleClick: false);
                        await Task.Delay(150, ct).ConfigureAwait(false);
                        BackgroundSendKey(hwnd, VK_RETURN, 0x1C);
                        KeepPikPakInBackground(hwnd, previousForeground);
                        await Task.Delay(450, ct).ConfigureAwait(false);
                    }
                    GetWindowRect(hwnd, out winRect);
                }
            }
        }

        var selectorBounds = GetFolderSelectorBounds(winRect);
        var confirmFolderBtn = FindUiaElementByName(
            hwnd,
            new[] { "确定", "Confirm", "OK" },
            (el, r) =>
            {
                if (el.Current.ControlType != ControlType.Button) return false;
                var nm = (el.Current.Name ?? "").Trim();
                if (!string.Equals(nm, "确定", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(nm, "Confirm", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(nm, "OK", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                return r.Left >= selectorBounds.ModalLeft &&
                       r.Right <= selectorBounds.ModalRight &&
                       r.Top >= selectorBounds.ListBottom - 12 * scale;
            });

        var confirmed = false;
        if (confirmFolderBtn != null)
        {
            if (TryInvokeUiaElement(confirmFolderBtn))
            {
                KeepPikPakInBackground(hwnd, previousForeground);
                LogDiag($"Confirmed target folder '{folderName}' via UIA InvokePattern on '确定'.");
                await Task.Delay(500, ct).ConfigureAwait(false);
                GetWindowRect(hwnd, out winRect);
                confirmed = !IsFolderSelectorVisible(winRect);
            }

            if (!confirmed && InvokeOrClickElement(hwnd, confirmFolderBtn))
            {
                KeepPikPakInBackground(hwnd, previousForeground);
                LogDiag($"Clicked '确定' inside FolderSelector for '{folderName}'.");
                await Task.Delay(600, ct).ConfigureAwait(false);
                GetWindowRect(hwnd, out winRect);
                confirmed = !IsFolderSelectorVisible(winRect);
            }
        }

        if (!confirmed && IsFolderSelectorVisible(winRect))
        {
            var blueBtn = FindPikPakBlueButtonOnScreen(hwnd, sidebarOnly: false);
            if (blueBtn != null)
            {
                BackgroundClickScreenPoint(hwnd, blueBtn.Value.ScreenX, blueBtn.Value.ScreenY);
                KeepPikPakInBackground(hwnd, previousForeground);
                LogDiag($"Confirmed target folder '{folderName}' via blue button fallback.");
                await Task.Delay(650, ct).ConfigureAwait(false);
                GetWindowRect(hwnd, out winRect);
                confirmed = !IsFolderSelectorVisible(winRect);
            }
        }

        if (!confirmed)
        {
            return false;
        }

        GetWindowRect(hwnd, out winRect);
        var refreshedModify = FindModifyButton(winRect, textareaRect);
        if (refreshedModify != null)
        {
            Rect refreshedRect = Rect.Empty;
            try { refreshedRect = refreshedModify.Current.BoundingRectangle; } catch { refreshedRect = Rect.Empty; }
            var postLabels = CollectVisibleLabeledElements(hwnd, winRect, scale);
            var verified = IsFolderAlreadySelectedOnSaveRow(refreshedRect, postLabels, folderName, scale);
            LogDiag($"Post-confirm save-row verification for '{folderName}': {verified}");
        }

        return true;
    }

    private static async Task<(bool Ok, string FailureReason)> FocusPasteAndSubmitCloudDownloadAsync(
        IntPtr hwnd,
        string magnetPayload,
        AppConfig cfg,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        EnsureWindowReadyInBackground(hwnd, previousForeground);
        GetWindowRect(hwnd, out var winRect);
        var scale = GetDpiScale(hwnd);

        AutomationElement? FindCloudTextareaElement(RECT wr)
        {
            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                if (root == null) return null;
                var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                for (int i = 0; i < all.Count; i++)
                {
                    try
                    {
                        var el = all[i];
                        var ctype = el.Current.ControlType;
                        if (ctype != ControlType.Edit && ctype != ControlType.Document) continue;
                        if (!el.Current.IsEnabled || el.Current.IsOffscreen) continue;
                        var rect = el.Current.BoundingRectangle;
                        if (rect.IsEmpty || rect.Top < wr.Top + 90 * scale || rect.Height < 30 * scale) continue;
                        return el;
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
                // Ignore transient UIA errors while modal mounts
            }
            return null;
        }

        // Wait for the Cloud Download modal textarea to mount (3-tier self-healing on tray-restore/popup stalls)
        AutomationElement? textareaEl = null;
        for (var poll = 0; poll < 6 && textareaEl == null; poll++)
        {
            ct.ThrowIfCancellationRequested();
            GetWindowRect(hwnd, out winRect);
            textareaEl = FindCloudTextareaElement(winRect);
            if (textareaEl == null && poll < 5)
            {
                await Task.Delay(200, ct).ConfigureAwait(false);
            }
        }

        void TryDismissStartupPromoModal(RECT wr)
        {
            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                if (root == null) return;
                var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                for (int i = 0; i < all.Count; i++)
                {
                    try
                    {
                        var el = all[i];
                        if (!el.Current.IsEnabled || el.Current.IsOffscreen) continue;
                        var nm = (el.Current.Name ?? "").Trim();
                        if (!IsSafeStartupDismissLabel(nm)) continue;
                        var r = el.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Top <= wr.Top + 60 * scale) continue;
                        if (TryInvokeUiaElement(el) || InvokeOrClickElement(hwnd, el))
                        {
                            LogDiag($"Dismissed startup promo/notice button '{nm}'.");
                            break;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
                // Ignore transient UIA errors
            }
        }

        for (var openRetry = 0; openRetry < 2 && textareaEl == null; openRetry++)
        {
            ct.ThrowIfCancellationRequested();
            GetWindowRect(hwnd, out winRect);
            if (openRetry == 0)
            {
                LogDiag($"Cloud download textarea not mounted after first sidebar click ({DescribeWindowForDiag(hwnd)}); UIA=[{CollectVisibleUiaSample(hwnd)}]; trying Escape + safe dismiss + UIA Invoke.");
                BackgroundSendKey(hwnd, VK_ESCAPE, 0x01);
                KeepPikPakInBackground(hwnd, previousForeground);
                await Task.Delay(250, ct).ConfigureAwait(false);
                TryDismissStartupPromoModal(winRect);
                await Task.Delay(200, ct).ConfigureAwait(false);
                await ClickSidebarCloudDownloadAsync(hwnd, previousForeground, ct, tryUiaInvokeFirst: true).ConfigureAwait(false);
            }
            else
            {
                LogDiag($"Cloud download textarea still not mounted; retrying silent background click on '云下载' ({DescribeWindowForDiag(hwnd)}).");
                await ClickSidebarCloudDownloadAsync(hwnd, previousForeground, ct, tryUiaInvokeFirst: false).ConfigureAwait(false);
            }

            for (var poll = 0; poll < 8 && textareaEl == null; poll++)
            {
                ct.ThrowIfCancellationRequested();
                GetWindowRect(hwnd, out winRect);
                textareaEl = FindCloudTextareaElement(winRect);
                if (textareaEl == null && poll < 7)
                {
                    await Task.Delay(250, ct).ConfigureAwait(false);
                }
            }
        }

        if (textareaEl == null && IsUiaTreeAccessible(hwnd))
        {
            LogDiag($"Cloud download modal textarea still unavailable with accessible UIA tree ({DescribeWindowForDiag(hwnd)}); UIA=[{CollectVisibleUiaSample(hwnd)}]; aborting submit.");
            return (false, "未能打开 PikPak「云下载」弹窗，请确认 PikPak 已登录且无遮挡弹窗后重试");
        }

        var hadTextareaInitially = textareaEl != null;
        Rect textareaRect = Rect.Empty;
        if (textareaEl != null)
        {
            try { textareaRect = textareaEl.Current.BoundingRectangle; } catch { textareaRect = Rect.Empty; }
        }

        // Select the target cloud folder ("修改" -> enter folder -> "确定") before pasting magnets
        var cloudFolder = NormalizeCloudFolderName(cfg.PikPakCloudFolderName);
        if (!string.IsNullOrEmpty(cloudFolder))
        {
            var folderOk = await SelectCloudDownloadFolderInDialogAsync(hwnd, cloudFolder, textareaRect, previousForeground, ct).ConfigureAwait(false);
            if (!folderOk)
            {
                LogDiag($"First attempt to select folder '{cloudFolder}' returned False; retrying once before submitting.");
                await Task.Delay(400, ct).ConfigureAwait(false);
                GetWindowRect(hwnd, out winRect);
                folderOk = await SelectCloudDownloadFolderInDialogAsync(hwnd, cloudFolder, textareaRect, previousForeground, ct).ConfigureAwait(false);
            }
            LogDiag($"SelectCloudDownloadFolderInDialogAsync('{cloudFolder}') -> {folderOk}");

            GetWindowRect(hwnd, out winRect);
            textareaEl = FindCloudTextareaElement(winRect);
            if (textareaEl != null) hadTextareaInitially = true;
            textareaRect = Rect.Empty;
            if (textareaEl != null)
            {
                try { textareaRect = textareaEl.Current.BoundingRectangle; } catch { textareaRect = Rect.Empty; }
            }

            if (!folderOk)
            {
                var modifyOnSaveRow = FindUiaElementByName(
                    hwnd,
                    new[] { "修改", "Modify", "Change" },
                    (el, r) =>
                    {
                        var nm = (el.Current.Name ?? "").Trim();
                        if (!string.Equals(nm, "修改", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(nm, "Modify", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(nm, "Change", StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }
                        return r.Width <= 140 * scale && r.Height <= 50 * scale && r.Left >= winRect.Left + 180 * scale;
                    });
                if (modifyOnSaveRow != null)
                {
                    Rect modRect = Rect.Empty;
                    try { modRect = modifyOnSaveRow.Current.BoundingRectangle; } catch { modRect = Rect.Empty; }
                    var saveRowLabels = CollectVisibleLabeledElements(hwnd, winRect, scale);
                    if (!IsFolderAlreadySelectedOnSaveRow(modRect, saveRowLabels, cloudFolder, scale))
                    {
                        LogDiag($"Target folder guard triggered: save row beside '修改' does NOT show '{cloudFolder}'; dismissing modal to avoid saving into default folder.");
                        await DismissModalCancelOrEscapeAsync(hwnd, winRect, scale, previousForeground, ct).ConfigureAwait(false);
                        return (false, $"未能切换到指定云盘文件夹「{cloudFolder}」，已取消提交以免保存到默认目录");
                    }
                }
            }
        }

        bool? TryReadTextareaHasMagnet(AutomationElement? el)
        {
            if (el == null) return null;
            try
            {
                if (el.TryGetCurrentPattern(ValuePattern.Pattern, out var pat) && pat is ValuePattern vp)
                {
                    var val = vp.Current.Value ?? "";
                    return val.Contains("magnet:", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                // Ignore transient ValuePattern errors
            }
            try
            {
                if (el.TryGetCurrentPattern(TextPattern.Pattern, out var tPat) && tPat is TextPattern tp)
                {
                    var val = tp.DocumentRange.GetText(-1) ?? "";
                    return val.Contains("magnet:", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                // Ignore transient TextPattern errors
            }
            return null;
        }

        var usedValuePattern = false;

        async Task<bool> PopulateTextareaWithMagnetsAsync(bool forceTypingFallback = false)
        {
            GetWindowRect(hwnd, out winRect);
            textareaEl = FindCloudTextareaElement(winRect) ?? textareaEl;

            if (!forceTypingFallback)
            {
                // Tier 1: Silent UIA ValuePattern.SetValue (never steals foreground focus)
                if (textareaEl != null)
                {
                    try
                    {
                        if (textareaEl.TryGetCurrentPattern(ValuePattern.Pattern, out var vPat) && vPat is ValuePattern vp && !vp.Current.IsReadOnly)
                        {
                            vp.SetValue(magnetPayload);
                            await Task.Delay(220, ct).ConfigureAwait(false);
                            GetWindowRect(hwnd, out winRect);
                            textareaEl = FindCloudTextareaElement(winRect) ?? textareaEl;
                            if (TryReadTextareaHasMagnet(textareaEl) == true)
                            {
                                usedValuePattern = true;
                                LogDiag("Populated cloud textarea via UIA ValuePattern.SetValue.");
                                return true;
                            }
                        }
                    }
                    catch
                    {
                        // Fall through to silent WM_CHAR tier
                    }
                }
            }

            // Tier 2: Silent background click + WM_CHAR typing (no SetFocus / no foreground wake)
            GetWindowRect(hwnd, out winRect);
            textareaEl = FindCloudTextareaElement(winRect) ?? textareaEl;
            if (textareaEl != null)
            {
                try
                {
                    var r = textareaEl.Current.BoundingRectangle;
                    if (!r.IsEmpty)
                    {
                        BackgroundClickScreenPoint(
                            hwnd,
                            (int)Math.Round(r.Left + Math.Min(r.Width / 2.0, 120 * scale)),
                            (int)Math.Round(r.Top + Math.Min(r.Height / 2.0, 40 * scale)));
                        KeepPikPakInBackground(hwnd, previousForeground);
                    }
                }
                catch
                {
                    // Ignore transient click error
                }
                await Task.Delay(200, ct).ConfigureAwait(false);
            }
            else
            {
                await Task.Delay(350, ct).ConfigureAwait(false);
            }

            LogDiag(forceTypingFallback
                ? $"Typing {magnetPayload.Split('\n').Length} magnet lines silently via WM_CHAR fallback to refresh form state..."
                : $"Typing {magnetPayload.Split('\n').Length} magnet lines silently into cloud dialog...");
            await BackgroundTypeTextAsync(hwnd, magnetPayload, ct).ConfigureAwait(false);
            KeepPikPakInBackground(hwnd, previousForeground);
            await Task.Delay(220, ct).ConfigureAwait(false);
            usedValuePattern = false;
            LogDiag("Finished typing magnets into cloud dialog.");

            GetWindowRect(hwnd, out winRect);
            textareaEl = FindCloudTextareaElement(winRect) ?? textareaEl;
            var presentAfterType = TryReadTextareaHasMagnet(textareaEl);
            LogDiag($"Textarea magnet presence after silent WM_CHAR: {presentAfterType}");
            return presentAfterType != false;
        }

        _ = await PopulateTextareaWithMagnetsAsync().ConfigureAwait(false);

        await Task.Delay(Math.Clamp(cfg.PikPakConfirmDelayMs, 500, 10000), ct).ConfigureAwait(false);

        if (!cfg.PikPakAutoConfirm) return (true, "");

        var didMidLoopRepopulate = false;
        var lastAttemptUsedInvoke = false;
        for (var attempt = 0; attempt < 6; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            EnsureWindowReadyInBackground(hwnd, previousForeground);
            GetWindowRect(hwnd, out winRect);

            if (attempt == 2 && !didMidLoopRepopulate && hadTextareaInitially)
            {
                var curTa = FindCloudTextareaElement(winRect);
                var hasMagnetNow = curTa != null ? TryReadTextareaHasMagnet(curTa) : null;
                if (curTa != null && (hasMagnetNow != true || usedValuePattern))
                {
                    didMidLoopRepopulate = true;
                    LogDiag($"Cloud download modal still open at attempt 3 (hasMagnet={hasMagnetNow}, usedValuePattern={usedValuePattern}); repopulating textarea silently.");
                    _ = await PopulateTextareaWithMagnetsAsync(forceTypingFallback: hasMagnetNow == true && usedValuePattern).ConfigureAwait(false);
                    await Task.Delay(750, ct).ConfigureAwait(false);
                    GetWindowRect(hwnd, out winRect);
                }
            }

            var currentTaForBounds = FindCloudTextareaElement(winRect);
            if (currentTaForBounds != null)
            {
                try { textareaRect = currentTaForBounds.Current.BoundingRectangle; } catch { /* keep previous textareaRect */ }
            }

            var clickedX = -1;
            var clickedY = -1;
            var clickedViaUiaInvoke = false;

            // Layer 1: UIA keyword scan below textarea across Button / Text / Custom / Group / Pane controls
            var confirmBtn = FindUiaElementByName(
                hwnd,
                ConfirmButtonKeywords,
                (el, r) =>
                {
                    var ctype = el.Current.ControlType;
                    if (ctype != ControlType.Button &&
                        ctype != ControlType.Text &&
                        ctype != ControlType.Custom &&
                        ctype != ControlType.Group &&
                        ctype != ControlType.Pane)
                    {
                        return false;
                    }

                    if (r.Left < winRect.Left + 185 * scale || r.Top < winRect.Top + 110 * scale) return false;
                    if (!textareaRect.IsEmpty && !IsConfirmButtonBelowTextarea(r.Top, textareaRect.Bottom, scale)) return false;
                    if (r.Width < 50 * scale || r.Width > 500 * scale || r.Height < 20 * scale || r.Height > 80 * scale) return false;
                    var nm = (el.Current.Name ?? "").Trim();
                    return !ExcludeButtonKeywords.Any(ex => nm.Contains(ex, StringComparison.OrdinalIgnoreCase));
                });

            if (confirmBtn != null)
            {
                var btnName = "";
                var btnType = "";
                try
                {
                    btnName = (confirmBtn.Current.Name ?? "").Trim();
                    btnType = confirmBtn.Current.ControlType.ProgrammaticName;
                    var rect = confirmBtn.Current.BoundingRectangle;
                    if (!rect.IsEmpty && rect.Width > 2 && rect.Height > 2)
                    {
                        clickedX = (int)Math.Round(rect.Left + rect.Width / 2.0);
                        clickedY = (int)Math.Round(rect.Top + rect.Height / 2.0);
                    }

                    var preferInvoke = attempt % 2 == 0 || !lastAttemptUsedInvoke;
                    if (preferInvoke && TryInvokeUiaElement(confirmBtn))
                    {
                        clickedViaUiaInvoke = true;
                        lastAttemptUsedInvoke = true;
                        LogDiag($"Invoked cloud confirm button '{btnName}' ({btnType}) via UIA InvokePattern (attempt {attempt + 1}).");
                    }
                    else if (clickedX >= 0)
                    {
                        BackgroundClickScreenPoint(hwnd, clickedX, clickedY);
                        lastAttemptUsedInvoke = false;
                        LogDiag($"Clicked cloud confirm button '{btnName}' ({btnType}) via UIA at ({clickedX},{clickedY}) (attempt {attempt + 1}).");
                    }
                    KeepPikPakInBackground(hwnd, previousForeground);
                }
                catch
                {
                    clickedX = -1;
                }
            }

            // Layer 2: Background PrintWindow scan for primary-blue button (#306EFF) below textarea
            if (!clickedViaUiaInvoke && clickedX < 0)
            {
                var blueHit = FindPikPakBlueButtonOnScreen(hwnd, sidebarOnly: false);
                if (blueHit != null)
                {
                    clickedX = blueHit.Value.ScreenX;
                    clickedY = blueHit.Value.ScreenY;
                    BackgroundClickScreenPoint(hwnd, clickedX, clickedY);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    lastAttemptUsedInvoke = false;
                    LogDiag($"Clicked cloud confirm button via visual scan at ({clickedX},{clickedY}) (attempt {attempt + 1}).");
                }
            }

            if (clickedViaUiaInvoke)
            {
                await Task.Delay(700, ct).ConfigureAwait(false);
                GetWindowRect(hwnd, out winRect);
                if (!hadTextareaInitially || FindCloudTextareaElement(winRect) == null)
                {
                    LogDiag("Cloud download modal closed after confirm invoke.");
                    return (true, "");
                }
                LogDiag("Cloud download modal still open after confirm invoke; retrying...");
                continue;
            }

            if (clickedX >= 0)
            {
                await Task.Delay(700, ct).ConfigureAwait(false);
                GetWindowRect(hwnd, out winRect);
                if (!hadTextareaInitially || FindCloudTextareaElement(winRect) == null)
                {
                    LogDiag("Cloud download modal closed after confirm click.");
                    return (true, "");
                }

                var secondCheck = FindPikPakBlueButtonOnScreen(hwnd, sidebarOnly: false);
                if (secondCheck != null &&
                    Math.Abs(secondCheck.Value.ScreenX - clickedX) <= 10 &&
                    Math.Abs(secondCheck.Value.ScreenY - clickedY) <= 10)
                {
                    BackgroundClickScreenPoint(hwnd, secondCheck.Value.ScreenX, secondCheck.Value.ScreenY);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(650, ct).ConfigureAwait(false);
                    GetWindowRect(hwnd, out winRect);
                    if (FindCloudTextareaElement(winRect) == null)
                    {
                        LogDiag("Cloud download modal closed after second confirm click.");
                        return (true, "");
                    }
                }

                LogDiag("Cloud download modal still open after confirm click; retrying...");
                continue;
            }

            if (attempt < 5)
            {
                await Task.Delay(450, ct).ConfigureAwait(false);
            }
        }

        // Last resort: Ctrl+Enter posted in background
        LogDiag($"FocusPasteAndSubmitCloudDownloadAsync exhausting 6 attempts without confirmed modal close (hadTextarea={hadTextareaInitially}); sending Ctrl+Enter fallback.");
        BackgroundSendCtrlEnter(hwnd);
        KeepPikPakInBackground(hwnd, previousForeground);
        return (false, "已后台填入磁链，但未检测到 PikPak 确认下载按钮，请手动点击下载");
    }

    public static bool IsBatchCollectionTask(DownloadTaskItem? task)
    {
        if (task == null) return false;
        var ep = (task.EpisodeDisplay ?? "").Trim();
        if (ep.StartsWith("EP ", StringComparison.OrdinalIgnoreCase) &&
            !ep.Contains('-', StringComparison.Ordinal) &&
            !ep.Contains('~', StringComparison.Ordinal) &&
            !ep.Contains('～', StringComparison.Ordinal))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(ep))
        {
            if (ep.Contains("合集", StringComparison.OrdinalIgnoreCase) ||
                ep.Contains("全集", StringComparison.OrdinalIgnoreCase) ||
                ep.Contains("Batch", StringComparison.OrdinalIgnoreCase) ||
                ep.Contains("Complete", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(ep, @"\d{1,3}\s*[-~～]\s*\d{1,3}"))
            {
                return true;
            }
        }

        var title = (task.Title ?? "").Trim();
        if (string.IsNullOrEmpty(title)) return false;

        return title.Contains("合集", StringComparison.OrdinalIgnoreCase) ||
               title.Contains("全集", StringComparison.OrdinalIgnoreCase) ||
               title.Contains("Batch", StringComparison.OrdinalIgnoreCase) ||
               title.Contains("Complete", StringComparison.OrdinalIgnoreCase) ||
               Regex.IsMatch(title, @"全\s*\d+\s*[话話集]") ||
               Regex.IsMatch(title, @"(?:^|[\[\(（【\s_-])(?:EP)?\d{1,3}\s*[-~～]\s*(?:EP)?\d{1,3}(?:v\d)?(?:$|[\]\)）】\s_.-])", RegexOptions.IgnoreCase);
    }

    public static bool LooksLikeMediaOrSubtitleFileName(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return false;
        var s = label.Trim();
        return Regex.IsMatch(
            s,
            @"\.(?:mkv|mp4|avi|mov|ts|flv|wmv|m4v|ass|srt|ssa|sub|idx|zip|rar|7z|nfo|txt|flac|mp3|mka)(?:\s*(?:\.\.\.|…))?$",
            RegexOptions.IgnoreCase);
    }

    public static bool IsDownloadConfirmModalOpen(IReadOnlyCollection<string> visibleTexts)
    {
        if (visibleTexts == null || visibleTexts.Count == 0) return false;

        var hasModalCue = false;
        var hasCancel = false;
        var hasConfirmAction = false;
        var hasRename = false;
        var hasDelete = false;

        foreach (var raw in visibleTexts)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var text = raw.Trim();

            if (text.Contains("查看详细信息", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (text.Contains("删除文件吗", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("永久删除", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("彻底删除", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("选择文件夹", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("添加链接", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("高速云下载", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.Equals(text, "重命名", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "Rename", StringComparison.OrdinalIgnoreCase))
            {
                hasRename = true;
            }
            if (string.Equals(text, "删除", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "Delete", StringComparison.OrdinalIgnoreCase))
            {
                hasDelete = true;
            }

            if (text.Contains("无需确认直接下载", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("不再提示", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("下载路径", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("选择下载路径", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("选择保存路径", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("保存路径", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("保存到", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("默认下载路径", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Don't ask again", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Download path", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Save path", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Save to", StringComparison.OrdinalIgnoreCase))
            {
                hasModalCue = true;
            }

            if (string.Equals(text, "取消", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "Cancel", StringComparison.OrdinalIgnoreCase))
            {
                hasCancel = true;
            }

            if (string.Equals(text, "下载", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "开始下载", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "立即下载", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "确定", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "确认", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "Download", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "Confirm", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "OK", StringComparison.OrdinalIgnoreCase))
            {
                hasConfirmAction = true;
            }
        }

        if (!hasModalCue && hasRename && hasDelete)
        {
            return false;
        }

        return hasModalCue && hasCancel && hasConfirmAction;
    }

    private static readonly string[] ContextMenuDownloadNames =
    {
        "下载到设备", "下载到本地", "本地下载", "高速下载", "下载", "Download to device", "Download"
    };

    private static readonly string[] ContextMenuExcludeSubstrings =
    {
        "云下载", "PC 上的下载", "下载管理", "下载列表", "离线下载", "下载链接", "复制下载", "下载客户端",
        "无需确认", "直接下载", "不再提示", "确认", "取消", "选择路径", "默认路径", "下载路径"
    };

    public static bool IsValidContextDownloadMenuLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return false;
        var nm = label.Trim();
        if (ContextMenuExcludeSubstrings.Any(ex => nm.Contains(ex, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }
        return ContextMenuDownloadNames.Any(inc =>
            string.Equals(nm, inc, StringComparison.OrdinalIgnoreCase) ||
            nm.Contains(inc, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly string[] ContextMenuDeleteNames =
    {
        "移入回收站", "移至回收站", "放入回收站", "删除到回收站", "删除",
        "Move to trash", "Move to Trash", "Trash", "Delete"
    };

    private static readonly string[] ContextMenuDeleteExcludeSubstrings =
    {
        "彻底删除", "永久删除", "清空", "删除记录", "仅删除记录", "从列表移除",
        "删除文件吗", "删除中", "删除成功", "Delete the file", "Deleting",
        "Delete permanently", "Permanent", "Empty", "取消", "Cancel"
    };

    public static bool IsValidContextDeleteMenuLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return false;
        var nm = label.Trim();
        if (ContextMenuDeleteExcludeSubstrings.Any(ex => nm.Contains(ex, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }
        return ContextMenuDeleteNames.Any(inc =>
            string.Equals(nm, inc, StringComparison.OrdinalIgnoreCase) ||
            nm.Contains(inc, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly HashSet<string> DownloadQueueChromeLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "PC 上的下载", "Downloads", "下载中", "Downloading", "已完成", "Completed",
        "全部开始", "全部暂停", "全部继续", "全部删除", "全部取消", "取消全部",
        "清空", "清空记录", "清除记录", "清除已完成", "删除记录",
        "打开文件夹", "打开下载目录", "打开文件位置", "打开所在文件夹",
        "按时间", "按名称", "排序", "传输列表", "下载管理", "下载列表",
        "设置", "最近保存", "全部文件", "回收站", "云下载", "Premium",
        "PikPak 云盘", "帮助中心", "兑换码", "avatar", "我的分享",
        "播放历史", "已加星标", "引荐奖励计划", "引荐奖励计划 activity",
        "云盘", "我的文件", "离线下载"
    };

    private static bool IsDownloadQueueEmptyMarker(string text) =>
        string.Equals(text, "暂无", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(text, "Empty", StringComparison.OrdinalIgnoreCase) ||
        (text.StartsWith("暂无", StringComparison.Ordinal) && text.Length <= 16) ||
        text.Contains("暂无下载中的任务", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("暂无下载任务", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("暂无任务", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("暂无内容", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("暂无记录", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("暂无数据", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("暂无文件", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("没有下载任务", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("没有正在下载", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("No downloading", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("No downloads", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("No download tasks", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("No tasks", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Evaluates visible UI strings in PikPak's "PC 上的下载 -> 下载中" panel.
    /// Returns State: "active" | "failed" | "paused" | "idle" | "wrong_view" | "uncertain".
    /// Never assumes an unrecognized or crowded screen is idle.
    /// </summary>
    public static (string State, string Detail) EvaluateDeviceDownloadQueueState(IReadOnlyCollection<string> visibleTexts)
    {
        var hasActive = false;
        var hasFailed = false;
        var hasPaused = false;
        var hasDownloadsHeader = false;
        var hasExplicitZeroBadge = false;
        var hasExplicitEmptyMarker = false;
        var hasCompletedTabOnlyMarker = false;
        var nonChromeCount = 0;
        var fileOrSizeRowCount = 0;

        if (visibleTexts != null)
        {
            foreach (var raw in visibleTexts)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var text = raw.Trim();

                if (string.Equals(text, "PC 上的下载", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "Downloads", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "下载中", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "Downloading", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "已完成", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "Completed", StringComparison.OrdinalIgnoreCase) ||
                    Regex.IsMatch(text, @"^(?:下载中|Downloading|已完成|Completed)\s*(?:[\(（]\s*\d+\s*[\)）]|\s+\d+)$", RegexOptions.IgnoreCase))
                {
                    hasDownloadsHeader = true;
                }

                if (text.Contains("清空记录", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("清除记录", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("清除已完成", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("打开所在文件夹", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("打开文件位置", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "下载完成", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "已下载", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Clear history", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Clear completed", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Open folder", StringComparison.OrdinalIgnoreCase))
                {
                    hasCompletedTabOnlyMarker = true;
                }

                // Non-zero active badge like "下载中 (3)" / "Downloading (2)" / "下载中 12"
                if (Regex.IsMatch(text, @"^(?:下载中|Downloading)\s*(?:[\(（]\s*[1-9]\d*\s*[\)）]|[1-9]\d*)$", RegexOptions.IgnoreCase))
                {
                    hasDownloadsHeader = true;
                    hasActive = true;
                    continue;
                }

                if (Regex.IsMatch(text, @"^(?:下载中|Downloading)\s*(?:[\(（]\s*0\s*[\)）]|0)$", RegexOptions.IgnoreCase))
                {
                    hasDownloadsHeader = true;
                    hasExplicitZeroBadge = true;
                    continue;
                }

                if (Regex.IsMatch(text, @"^(?:已完成|Completed)\s*(?:[\(（]\s*\d+\s*[\)）]|\d+)$", RegexOptions.IgnoreCase))
                {
                    hasDownloadsHeader = true;
                    continue;
                }

                if (IsDownloadQueueEmptyMarker(text))
                {
                    hasExplicitEmptyMarker = true;
                    continue;
                }

                if (DownloadQueueChromeLabels.Contains(text)) continue;
                if (text.StartsWith("全部", StringComparison.Ordinal)) continue;
                if (text.StartsWith("最大并行", StringComparison.OrdinalIgnoreCase) ||
                    text.StartsWith("Max concurrent", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("引荐奖励计划", StringComparison.OrdinalIgnoreCase)) continue;
                if (Regex.IsMatch(text, @"^\d{1,6}\+?$")) continue;

                if (Regex.IsMatch(text, @"\d+(?:\.\d+)?\s*(?:B|KB|MB|GB|TB)/s", RegexOptions.IgnoreCase) ||
                    Regex.IsMatch(text, @"\d+(?:\.\d+)?\s*%") ||
                    Regex.IsMatch(text, @"\d+(?:\.\d+)?\s*(?:B|KB|MB|GB|TB)\s*/\s*\d+(?:\.\d+)?\s*(?:B|KB|MB|GB|TB)", RegexOptions.IgnoreCase) ||
                    Regex.IsMatch(text, @"\b\d+\s*/\s*[1-9]\d*\b") ||
                    text.Contains("高速下载中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("正在下载", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("等待下载", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("等待中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("排队中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("队列中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("准备下载", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("准备中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("获取下载链接", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("获取中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("解析中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("初始化", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("校验中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("连接中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("合并中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("加载中", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("创建任务", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Downloading", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Queued", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Waiting", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Pending", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Preparing", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Connecting", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Verifying", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Parsing", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("剩余", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("remaining", StringComparison.OrdinalIgnoreCase))
                {
                    hasActive = true;
                    nonChromeCount++;
                    continue;
                }

                if (text.Contains("下载失败", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("下载出错", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("Download failed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "失败", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "Failed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "重试", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "Retry", StringComparison.OrdinalIgnoreCase))
                {
                    hasFailed = true;
                    nonChromeCount++;
                    continue;
                }

                if (text.Contains("已暂停", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("暂停中", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "暂停", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(text, "Paused", StringComparison.OrdinalIgnoreCase))
                {
                    hasPaused = true;
                    nonChromeCount++;
                    continue;
                }

                nonChromeCount++;
                var isSizeOnly = Regex.IsMatch(text, @"^\d+(?:\.\d+)?\s*(?:B|KB|MB|GB|TB)$", RegexOptions.IgnoreCase);
                var isLongFileLike = text.Length >= 15 &&
                                     !text.Contains("暂无", StringComparison.OrdinalIgnoreCase) &&
                                     !text.Contains("提示", StringComparison.OrdinalIgnoreCase);
                if (LooksLikeMediaOrSubtitleFileName(text) || isSizeOnly || isLongFileLike)
                {
                    fileOrSizeRowCount++;
                }
            }
        }

        if (hasActive) return ("active", "仍有任务正在下载或排队中");
        if (hasFailed) return ("failed", "检测到下载失败任务");
        if (hasPaused) return ("paused", "检测到已暂停的下载任务");
        if (!hasDownloadsHeader) return ("wrong_view", "当前界面不在「PC 上的下载」页面");
        if (hasCompletedTabOnlyMarker && (nonChromeCount > 0 || fileOrSizeRowCount > 0))
        {
            return ("wrong_view", "当前可能位于「已完成」标签页，需切回「下载中」");
        }
        if (fileOrSizeRowCount > 0) return ("active", $"「下载中」列表仍存在 {fileOrSizeRowCount} 项文件/任务");
        if ((hasExplicitEmptyMarker || hasExplicitZeroBadge) && nonChromeCount == 0)
        {
            return ("idle", "下载中列表为空");
        }

        var totalCount = visibleTexts?.Count ?? 0;
        if (nonChromeCount > 0 || totalCount > 18)
        {
            return ("uncertain", $"下载页面仍有 {nonChromeCount} 条未识别文本（共 {totalCount} 项），暂不判定为空");
        }

        return ("idle", "下载中列表为空");
    }

    /// <summary>
    /// Classifies PikPak's active modal dialog from visible UIA texts so cleanup never acts on a Rename or Permanent-Delete dialog.
    /// Returns "permanent_delete" | "trash" | "rename" | "none".
    /// </summary>
    public static string ClassifyModalDialog(IReadOnlyCollection<string> visibleTexts)
    {
        var hasTrash = false;
        var hasRename = false;
        var hasCancel = false;
        var isContextMenu = false;

        foreach (var raw in visibleTexts)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var text = raw.Trim();

            if (text.Contains("永久删除", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("彻底删除", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("清空回收站", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Delete permanently", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Empty trash", StringComparison.OrdinalIgnoreCase))
            {
                return "permanent_delete";
            }

            if (text.Contains("删除文件吗", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("可在回收站中找回", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("移入回收站", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("移至回收站", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("放入回收站", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Delete the file?", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("restored from the Trash", StringComparison.OrdinalIgnoreCase))
            {
                hasTrash = true;
            }

            if (string.Equals(text, "重命名", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "Rename", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("请输入新名称", StringComparison.OrdinalIgnoreCase))
            {
                hasRename = true;
            }

            if (string.Equals(text, "取消", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "Cancel", StringComparison.OrdinalIgnoreCase))
            {
                hasCancel = true;
            }

            if (text.Contains("下载到设备", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Download to device", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("查看详细信息", StringComparison.OrdinalIgnoreCase))
            {
                isContextMenu = true;
            }
        }

        if (hasTrash) return "trash";
        if (hasRename && hasCancel && !isContextMenu) return "rename";
        return "none";
    }

    private static List<string> CollectVisibleContentTexts(IntPtr hwnd, RECT winRect, double scale)
    {
        var visibleTexts = new List<string>();
        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            if (root != null)
            {
                var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                for (int i = 0; i < all.Count; i++)
                {
                    try
                    {
                        var el = all[i];
                        if (!el.Current.IsEnabled || el.Current.IsOffscreen) continue;
                        var nm = (el.Current.Name ?? "").Trim();
                        if (string.IsNullOrWhiteSpace(nm)) continue;
                        var r = el.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Left < winRect.Left + 160 * scale || r.Top < winRect.Top + 85 * scale) continue;
                        visibleTexts.Add(nm);
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
        }
        catch
        {
            // Ignore transient UIA failures while page redraws
        }
        return visibleTexts;
    }

    private static (IntPtr WindowHwnd, AutomationElement Element)? FindContextMenuActionElement(
        IntPtr mainHwnd,
        RECT winRect,
        double scale,
        int clickX,
        int clickY,
        string[] candidateNames,
        Func<AutomationElement, string, bool> validator,
        double maxDx = 420.0,
        double maxDy = 700.0,
        double maxItemHeight = 64.0,
        double maxItemWidth = 340.0)
    {
        // Scan small popup windows first (Electron context menu HWND), then main window strictly near the right-click point
        var allWins = FindAllVisiblePikPakWindows(20, 20)
            .OrderBy(w => w == mainHwnd ? 1 : 0)
            .ToList();

        foreach (var targetWin in allWins)
        {
            var isMain = targetWin == mainHwnd;
            var hit = FindUiaElementByName(
                targetWin,
                candidateNames,
                (el, r) =>
                {
                    var ctype = el.Current.ControlType;
                    if (ctype == ControlType.CheckBox || ctype == ControlType.Edit) return false;
                    if (r.Height > maxItemHeight * scale || r.Width > maxItemWidth * scale) return false;
                    var nm = (el.Current.Name ?? "").Trim();
                    if (isMain)
                    {
                        if (r.Left < winRect.Left + 160 * scale || r.Top < winRect.Top + 145 * scale) return false;
                        if (Math.Abs(r.Left - clickX) > maxDx * scale || Math.Abs(r.Top - clickY) > maxDy * scale) return false;
                    }
                    return validator(el, nm);
                });

            if (hit != null)
            {
                try
                {
                    var hr = hit.Current.BoundingRectangle;
                    LogDiag($"Matched context-menu item: '{hit.Current.Name}' type={hit.Current.ControlType.ProgrammaticName} rect=({hr.Left:F0},{hr.Top:F0},{hr.Width:F0}x{hr.Height:F0}) (isMain={isMain})");
                }
                catch { /* ignore */ }
                return (targetWin, hit);
            }
        }

        return null;
    }

    private static (IntPtr WindowHwnd, AutomationElement Element)? FindContextMenuDownloadElement(
        IntPtr mainHwnd,
        RECT winRect,
        double scale,
        int clickX,
        int clickY)
    {
        return FindContextMenuActionElement(
            mainHwnd, winRect, scale, clickX, clickY,
            ContextMenuDownloadNames,
            (el, nm) =>
            {
                // Reject modal submit Button labeled bare "下载"/"Download" so only right-click menu items match
                if (el.Current.ControlType == ControlType.Button &&
                    (string.Equals(nm, "下载", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(nm, "Download", StringComparison.OrdinalIgnoreCase)))
                {
                    return false;
                }
                return IsValidContextDownloadMenuLabel(nm);
            });
    }

    private static (IntPtr WindowHwnd, AutomationElement Element)? FindContextMenuDeleteElement(
        IntPtr mainHwnd,
        RECT winRect,
        double scale,
        int clickX,
        int clickY)
    {
        return FindContextMenuActionElement(
            mainHwnd, winRect, scale, clickX, clickY,
            ContextMenuDeleteNames,
            (el, nm) =>
            {
                if (nm.EndsWith("?", StringComparison.Ordinal) ||
                    nm.EndsWith("？", StringComparison.Ordinal) ||
                    nm.EndsWith("…", StringComparison.Ordinal) ||
                    nm.EndsWith("...", StringComparison.Ordinal))
                {
                    return false;
                }
                // Reject modal confirm Button labeled bare "删除"/"Delete" so only right-click menu items match
                if (el.Current.ControlType == ControlType.Button &&
                    (string.Equals(nm, "删除", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(nm, "Delete", StringComparison.OrdinalIgnoreCase)))
                {
                    return false;
                }
                return IsValidContextDeleteMenuLabel(nm);
            });
    }

    private static (
        List<(AutomationElement El, string Name, Rect Rect)> ContentEls,
        List<(AutomationElement El, string Name, Rect Rect)> AllTimestampEls,
        List<(AutomationElement El, string Name, Rect Rect)> RecentTimestampEls)
        ScanRecentViewElements(
            IntPtr hwnd,
            RECT winRect,
            double scale,
            DateTime submitStartTime,
            DateTime now,
            string? excludeFolderName = null)
    {
        var contentEls = new List<(AutomationElement El, string Name, Rect Rect)>();
        var allTimestampEls = new List<(AutomationElement El, string Name, Rect Rect)>();
        var recentTimestampEls = new List<(AutomationElement El, string Name, Rect Rect)>();
        var excludedFolder = NormalizeCloudFolderName(excludeFolderName);

        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            if (root != null)
            {
                var all = root.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                for (int i = 0; i < all.Count; i++)
                {
                    try
                    {
                        var el = all[i];
                        if (!el.Current.IsEnabled || el.Current.IsOffscreen) continue;
                        var nm = (el.Current.Name ?? "").Trim();
                        if (string.IsNullOrWhiteSpace(nm)) continue;
                        var r = el.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Left < winRect.Left + 185 * scale || r.Top < winRect.Top + 150 * scale || r.Width < 30 * scale) continue;

                        if (LooksLikeTimestampText(nm))
                        {
                            allTimestampEls.Add((el, nm, r));
                            if (IsSavedAtOrAfter(nm, submitStartTime, now))
                            {
                                recentTimestampEls.Add((el, nm, r));
                            }
                            continue;
                        }

                        if (!string.IsNullOrEmpty(excludedFolder) &&
                            string.Equals(nm, excludedFolder, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (!IsForbiddenDownloadLabel(nm))
                        {
                            contentEls.Add((el, nm, r));
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
        }
        catch
        {
            contentEls.Clear();
            allTimestampEls.Clear();
            recentTimestampEls.Clear();
        }

        contentEls = contentEls
            .OrderBy(c => (int)Math.Round(c.Rect.Top / (60.0 * scale)))
            .ThenBy(c => c.Rect.Left)
            .ToList();

        return (contentEls, allTimestampEls, recentTimestampEls);
    }

    private static string? FindAdjacentTimestampName(
        Rect fileRect,
        List<(AutomationElement El, string Name, Rect Rect)> allTimestampEls,
        double scale)
    {
        var fileCenterX = fileRect.Left + fileRect.Width / 2.0;
        var ts = allTimestampEls
            .Where(t =>
            {
                var dy = t.Rect.Top - fileRect.Bottom;
                var horizOverlap = fileRect.Left <= t.Rect.Right + 20 * scale && fileRect.Right >= t.Rect.Left - 20 * scale;
                var dx = Math.Abs((t.Rect.Left + t.Rect.Width / 2.0) - fileCenterX);
                return dy >= -10 * scale && dy <= 65 * scale && (horizOverlap || dx <= 140 * scale);
            })
            .OrderBy(t => Math.Abs((t.Rect.Left + t.Rect.Width / 2.0) - fileCenterX) + Math.Max(0, t.Rect.Top - fileRect.Bottom))
            .FirstOrDefault();
        return ts.El != null ? ts.Name : null;
    }

    private static async Task NavigateToRecentViewAsync(
        IntPtr hwnd,
        bool forceRefresh,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        EnsureWindowReadyInBackground(hwnd, previousForeground);
        GetWindowRect(hwnd, out var winRect);
        var scale = GetDpiScale(hwnd);

        if (forceRefresh)
        {
            var allFilesBtn = FindUiaElementByName(
                hwnd,
                new[] { "全部文件", "All Files" },
                (el, r) => r.Left < winRect.Left + 240 * scale);
            if (allFilesBtn != null && InvokeOrClickElement(hwnd, allFilesBtn))
            {
                KeepPikPakInBackground(hwnd, previousForeground);
                await Task.Delay(450, ct).ConfigureAwait(false);
            }
        }

        var recentBtn = FindUiaElementByName(
            hwnd,
            new[] { "最近保存", "Recent" },
            (el, r) => r.Left < winRect.Left + 240 * scale);
        if (recentBtn != null && InvokeOrClickElement(hwnd, recentBtn))
        {
            KeepPikPakInBackground(hwnd, previousForeground);
            LogDiag($"Navigated to 最近保存 (forceRefresh={forceRefresh}).");
            await Task.Delay(forceRefresh ? 1300 : 900, ct).ConfigureAwait(false);
        }
    }

    private static async Task<bool> NavigateToCloudFolderViewAsync(
        IntPtr hwnd,
        string? cloudFolderName,
        bool forceRefresh,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        var folderName = NormalizeCloudFolderName(cloudFolderName);
        if (string.IsNullOrEmpty(folderName))
        {
            await NavigateToRecentViewAsync(hwnd, forceRefresh, previousForeground, ct).ConfigureAwait(false);
            return false;
        }

        EnsureWindowReadyInBackground(hwnd, previousForeground);
        GetWindowRect(hwnd, out var winRect);
        var scale = GetDpiScale(hwnd);

        if (!forceRefresh)
        {
            var fastBreadcrumb = FindUiaElementByName(
                hwnd,
                new[] { folderName },
                (el, r) =>
                {
                    var nm = (el.Current.Name ?? "").Trim();
                    return string.Equals(nm, folderName, StringComparison.OrdinalIgnoreCase) &&
                           r.Left >= winRect.Left + 180 * scale &&
                           r.Top >= winRect.Top + 60 * scale &&
                           r.Top < winRect.Top + 150 * scale;
                });
            if (fastBreadcrumb != null)
            {
                LogDiag($"Already inside cloud folder '全部文件/{folderName}' (fast breadcrumb check, forceRefresh=False).");
                return true;
            }
        }

        if (forceRefresh)
        {
            var recentBtn = FindUiaElementByName(
                hwnd,
                new[] { "最近保存", "Recent" },
                (el, r) => r.Left < winRect.Left + 240 * scale);
            if (recentBtn != null && InvokeOrClickElement(hwnd, recentBtn))
            {
                KeepPikPakInBackground(hwnd, previousForeground);
                await Task.Delay(600, ct).ConfigureAwait(false);
            }
        }

        GetWindowRect(hwnd, out winRect);
        var allFilesBtn = FindUiaElementByName(
            hwnd,
            new[] { "全部文件", "All Files" },
            (el, r) => r.Left < winRect.Left + 240 * scale);
        if (allFilesBtn != null && InvokeOrClickElement(hwnd, allFilesBtn))
        {
            KeepPikPakInBackground(hwnd, previousForeground);
            await Task.Delay(950, ct).ConfigureAwait(false);
        }

        AutomationElement? FindGridFolderEl(RECT wr) =>
            FindUiaElementByName(
                hwnd,
                new[] { folderName },
                (el, r) =>
                {
                    var nm = (el.Current.Name ?? "").Trim();
                    return string.Equals(nm, folderName, StringComparison.OrdinalIgnoreCase) &&
                           r.Left >= wr.Left + 185 * scale &&
                           r.Top >= wr.Top + 145 * scale;
                });

        AutomationElement? folderEl = null;
        for (var poll = 0; poll < 12 && folderEl == null; poll++)
        {
            ct.ThrowIfCancellationRequested();
            GetWindowRect(hwnd, out winRect);
            folderEl = FindGridFolderEl(winRect);

            if (folderEl == null && (poll == 4 || poll == 7))
            {
                var retryAllFiles = FindUiaElementByName(
                    hwnd,
                    new[] { "全部文件", "All Files" },
                    (el, r) => r.Left < winRect.Left + 240 * scale);
                if (retryAllFiles != null)
                {
                    var invoked = TryInvokeUiaElement(retryAllFiles);
                    if (!invoked)
                    {
                        _ = InvokeOrClickElement(hwnd, retryAllFiles);
                    }
                    else
                    {
                        await Task.Delay(200, ct).ConfigureAwait(false);
                        _ = InvokeOrClickElement(hwnd, retryAllFiles);
                    }
                    KeepPikPakInBackground(hwnd, previousForeground);
                    LogDiag($"Re-clicked '全部文件' silently while waiting for folder '{folderName}' (poll={poll + 1}, invoked={invoked}).");
                    await Task.Delay(950, ct).ConfigureAwait(false);
                    continue;
                }
            }

            if (folderEl == null && poll < 11)
            {
                await Task.Delay(450, ct).ConfigureAwait(false);
            }
        }

        if (folderEl != null)
        {
            Rect origRect = Rect.Empty;
            try { origRect = folderEl.Current.BoundingRectangle; } catch { origRect = Rect.Empty; }

            bool IsInsideTargetFolder(RECT wr)
            {
                var crumb = FindUiaElementByName(
                    hwnd,
                    new[] { folderName },
                    (el, r) =>
                    {
                        var nm = (el.Current.Name ?? "").Trim();
                        return string.Equals(nm, folderName, StringComparison.OrdinalIgnoreCase) &&
                               r.Left >= wr.Left + 180 * scale &&
                               r.Top >= wr.Top + 60 * scale &&
                               r.Top < wr.Top + 150 * scale;
                    });
                if (crumb != null) return true;

                var stillGrid = FindGridFolderEl(wr);
                if (stillGrid == null) return true;

                if (!origRect.IsEmpty)
                {
                    try
                    {
                        var afterRect = stillGrid.Current.BoundingRectangle;
                        if (Math.Abs(afterRect.Left - origRect.Left) > 18 * scale ||
                            Math.Abs(afterRect.Top - origRect.Top) > 18 * scale)
                        {
                            return true;
                        }
                        return false;
                    }
                    catch
                    {
                        return false;
                    }
                }
                return false;
            }

            var curFolderEl = folderEl;
            for (var enterAttempt = 0; enterAttempt < 3 && curFolderEl != null; enterAttempt++)
            {
                ct.ThrowIfCancellationRequested();
                if (enterAttempt == 0)
                {
                    InvokeOrClickElement(hwnd, curFolderEl, doubleClick: true);
                    KeepPikPakInBackground(hwnd, previousForeground);
                }
                else if (enterAttempt == 1)
                {
                    InvokeOrClickElement(hwnd, curFolderEl, doubleClick: true);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(150, ct).ConfigureAwait(false);
                    BackgroundSendKey(hwnd, VK_RETURN, 0x1C);
                    KeepPikPakInBackground(hwnd, previousForeground);
                }
                else
                {
                    LogDiag($"Double-click attempt 1-2 did not enter '{folderName}'; trying silent select + Enter.");
                    _ = InvokeOrClickElement(hwnd, curFolderEl, doubleClick: false);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(200, ct).ConfigureAwait(false);
                    BackgroundSendKey(hwnd, VK_RETURN, 0x1C);
                    KeepPikPakInBackground(hwnd, previousForeground);
                }
                await Task.Delay(950, ct).ConfigureAwait(false);

                GetWindowRect(hwnd, out winRect);
                if (IsInsideTargetFolder(winRect))
                {
                    LogDiag($"Navigated to cloud folder '全部文件/{folderName}' (forceRefresh={forceRefresh}, verified=True, attempt={enterAttempt + 1}).");
                    await Task.Delay(350, ct).ConfigureAwait(false);
                    return true;
                }

                LogDiag($"Double-click attempt {enterAttempt + 1} did not enter '{folderName}'; retrying...");
                curFolderEl = FindGridFolderEl(winRect);
            }
        }

        // Check whether PikPak is already inside the target folder (breadcrumb visible in top header band)
        GetWindowRect(hwnd, out winRect);
        var breadcrumbEl = FindUiaElementByName(
            hwnd,
            new[] { folderName },
            (el, r) =>
            {
                var nm = (el.Current.Name ?? "").Trim();
                return string.Equals(nm, folderName, StringComparison.OrdinalIgnoreCase) &&
                       r.Left >= winRect.Left + 180 * scale &&
                       r.Top >= winRect.Top + 60 * scale &&
                       r.Top < winRect.Top + 150 * scale;
            });
        if (breadcrumbEl != null)
        {
            LogDiag($"Already inside cloud folder '全部文件/{folderName}' (confirmed via header breadcrumb).");
            return true;
        }

        LogDiag($"Could not find cloud folder '{folderName}' under 全部文件; falling back to 最近保存.");
        await NavigateToRecentViewAsync(hwnd, forceRefresh, previousForeground, ct).ConfigureAwait(false);
        return false;
    }

    private static async Task<bool> TryConfirmDownloadModalAsync(
        IntPtr hwnd,
        double scale,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        GetWindowRect(hwnd, out var winRect);
        var texts = CollectVisibleContentTexts(hwnd, winRect, scale);
        if (!IsDownloadConfirmModalOpen(texts))
        {
            return false;
        }

        string[] confirmNames =
        {
            "下载", "开始下载", "立即下载", "确定", "确认",
            "Download", "Confirm", "OK"
        };

        var clicked = false;
        var wins = FindAllVisiblePikPakWindows(20, 20)
            .OrderBy(w => w == hwnd ? 1 : 0)
            .ToList();

        foreach (var win in wins)
        {
            var isMain = win == hwnd;
            var btn = FindUiaElementByName(
                win,
                confirmNames,
                (el, r) =>
                {
                    if (el.Current.ControlType != ControlType.Button) return false;
                    var nm = (el.Current.Name ?? "").Trim();
                    if (string.IsNullOrEmpty(nm)) return false;
                    if (ExcludeButtonKeywords.Any(ex => nm.Contains(ex, StringComparison.OrdinalIgnoreCase)) ||
                        nm.Contains("云下载", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                    if (isMain && r.Left < winRect.Left + 180 * scale) return false;
                    return confirmNames.Any(c => string.Equals(nm, c, StringComparison.OrdinalIgnoreCase));
                });

            if (btn != null && InvokeOrClickElement(win, btn))
            {
                KeepPikPakInBackground(hwnd, previousForeground);
                LogDiag($"Clicked download confirmation UIA button '{btn.Current.Name}'.");
                clicked = true;
                break;
            }
        }

        if (!clicked)
        {
            var blueBtn = FindPikPakBlueButtonOnScreen(hwnd, sidebarOnly: false);
            if (blueBtn != null)
            {
                BackgroundClickScreenPoint(hwnd, blueBtn.Value.ScreenX, blueBtn.Value.ScreenY);
                KeepPikPakInBackground(hwnd, previousForeground);
                LogDiag($"Clicked download confirmation modal via blue button fallback at ({blueBtn.Value.ScreenX},{blueBtn.Value.ScreenY}).");
                clicked = true;
            }
        }

        if (!clicked) return false;

        for (var wait = 0; wait < 4; wait++)
        {
            await Task.Delay(350, ct).ConfigureAwait(false);
            KeepPikPakInBackground(hwnd, previousForeground);
            GetWindowRect(hwnd, out winRect);
            if (!IsDownloadConfirmModalOpen(CollectVisibleContentTexts(hwnd, winRect, scale)))
            {
                return true;
            }
        }

        return true;
    }

    private static async Task<bool> WaitForCloudSavesCompleteAsync(
        IntPtr hwnd,
        List<DownloadTaskItem> tasks,
        HashSet<string>? beforeRecentNames,
        DateTime submitStartTime,
        string? cloudFolderName,
        bool beforeSnapshotInTargetFolder,
        IntPtr previousForeground,
        Action<string> onGlobalStatus,
        Action<DownloadTaskItem, string, double, string> onTaskUpdate,
        CancellationToken ct)
    {
        var normalizedFolder = NormalizeCloudFolderName(cloudFolderName);
        var hasBatchTasks = tasks.Any(IsBatchCollectionTask);
        var expectedCount = tasks.Count;
        var maxWaitSec = (double)Math.Clamp(tasks.Count * 8, 35, 120);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var consecutiveStablePolls = 0;
        var lastSignature = "";
        var lastFreshCount = 0;
        var inTargetFolder = false;

        for (var poll = 0; poll < 60; poll++)
        {
            ct.ThrowIfCancellationRequested();
            if (poll == 0 || lastFreshCount < expectedCount || poll % 2 == 0)
            {
                inTargetFolder = await NavigateToCloudFolderViewAsync(hwnd, normalizedFolder, forceRefresh: true, previousForeground, ct).ConfigureAwait(false);
            }

            GetWindowRect(hwnd, out var winRect);
            var scale = GetDpiScale(hwnd);
            var now = DateTime.Now;
            var (contentEls, allTimestampEls, _) =
                ScanRecentViewElements(hwnd, winRect, scale, submitStartTime, now, excludeFolderName: normalizedFolder);

            var canUseBefore = beforeRecentNames != null &&
                               (beforeRecentNames.Count > 0 || (inTargetFolder && beforeSnapshotInTargetFolder));

            var freshDistinct = new Dictionary<string, (int Qx, int Qy)>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in contentEls)
            {
                var key = (c.Name ?? "").Trim();
                if (string.IsNullOrEmpty(key) || IsForbiddenDownloadLabel(key)) continue;
                if (freshDistinct.ContainsKey(key)) continue;

                var adj = FindAdjacentTimestampName(c.Rect, allTimestampEls, scale);
                bool isFresh;
                if (!string.IsNullOrEmpty(adj))
                {
                    isFresh = IsSavedAtOrAfter(adj, submitStartTime, now);
                }
                else
                {
                    isFresh = canUseBefore && !beforeRecentNames!.Contains(key);
                }

                if (isFresh)
                {
                    var cx = c.Rect.Left + c.Rect.Width / 2.0;
                    var cy = c.Rect.Top + c.Rect.Height / 2.0;
                    freshDistinct[key] = ((int)Math.Round(cx / 40.0), (int)Math.Round(cy / 40.0));
                }
            }

            lastFreshCount = freshDistinct.Count;
            var signature = string.Join("|", freshDistinct
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => $"{kv.Key}@{kv.Value.Qx},{kv.Value.Qy}"));

            if (lastFreshCount > 0 && string.Equals(signature, lastSignature, StringComparison.Ordinal))
            {
                consecutiveStablePolls++;
            }
            else
            {
                consecutiveStablePolls = 0;
                lastSignature = signature;
            }

            var (ready, reason) = EvaluateCloudSaveReadiness(
                lastFreshCount,
                expectedCount,
                hasBatchTasks,
                consecutiveStablePolls,
                sw.Elapsed.TotalSeconds,
                maxWaitSec);

            var viewLabel = inTargetFolder ? normalizedFolder : "最近保存";
            LogDiag($"Cloud save poll #{poll + 1} ({viewLabel}) at {sw.Elapsed.TotalSeconds:F1}s: fresh={lastFreshCount}/{expectedCount}, stable={consecutiveStablePolls}, ready={ready} ({reason}).");
            onGlobalStatus($"正在等待云盘保存完成：{reason}...");
            foreach (var t in tasks)
            {
                onTaskUpdate(t, reason, 70, "");
            }

            if (ready)
            {
                return inTargetFolder;
            }

            await Task.Delay(2500, ct).ConfigureAwait(false);
        }

        return inTargetFolder;
    }

    private static async Task<List<(DownloadTaskItem Task, string MatchedLabel)>> LocateInMyPackAndDownloadAsync(
        IntPtr hwnd,
        List<DownloadTaskItem> tasks,
        HashSet<string>? beforeRecentNames,
        DateTime submitStartTime,
        string? cloudFolderName,
        IntPtr previousForeground,
        Action<DownloadTaskItem, string, double, string> onTaskUpdate,
        CancellationToken ct,
        bool beforeSnapshotInTargetFolder = false,
        bool skipInitialRefresh = false)
    {
        GetWindowRect(hwnd, out var winRect);
        var scale = GetDpiScale(hwnd);

        var normalizedFolder = NormalizeCloudFolderName(cloudFolderName);
        var pending = new HashSet<DownloadTaskItem>(tasks);
        var clickedLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var triggeredItems = new List<(DownloadTaskItem Task, string MatchedLabel)>();
        var batchTriggeredCounts = new Dictionary<DownloadTaskItem, int>();
        var sawConfirmDialog = false;

        bool IsBreadcrumbInNormalizedFolder(RECT wr)
        {
            if (string.IsNullOrEmpty(normalizedFolder)) return false;
            return FindUiaElementByName(
                hwnd,
                new[] { normalizedFolder },
                (el, r) =>
                {
                    var nm = (el.Current.Name ?? "").Trim();
                    return string.Equals(nm, normalizedFolder, StringComparison.OrdinalIgnoreCase) &&
                           r.Left >= wr.Left + 180 * scale &&
                           r.Top >= wr.Top + 60 * scale &&
                           r.Top < wr.Top + 150 * scale;
                }) != null;
        }

        for (var round = 0; round < 10 && pending.Count > 0; round++)
        {
            ct.ThrowIfCancellationRequested();
            var clickedCoordsThisRound = new List<(int X, int Y)>();
            bool inTargetFolder;
            if (round == 0 && skipInitialRefresh)
            {
                GetWindowRect(hwnd, out winRect);
                inTargetFolder = IsBreadcrumbInNormalizedFolder(winRect);
            }
            else
            {
                inTargetFolder = await NavigateToCloudFolderViewAsync(hwnd, normalizedFolder, forceRefresh: true, previousForeground, ct).ConfigureAwait(false);
            }
            var viewLabel = inTargetFolder ? normalizedFolder : "最近保存";

            GetWindowRect(hwnd, out winRect);
            var now = DateTime.Now;
            var (contentEls, allTimestampEls, recentTimestampEls) =
                ScanRecentViewElements(hwnd, winRect, scale, submitStartTime, now, excludeFolderName: normalizedFolder);

            LogDiag($"Round {round + 1} ({viewLabel}): scanned {contentEls.Count} file labels, {allTimestampEls.Count} timestamps ({recentTimestampEls.Count} after {submitStartTime:HH:mm:ss}).");

            bool IsAlreadyClicked(int cx, int cy, string? label) =>
                (!string.IsNullOrWhiteSpace(label) && clickedLabels.Contains(label.Trim())) ||
                clickedCoordsThisRound.Any(p => Math.Abs(p.X - cx) <= 24 * scale && Math.Abs(p.Y - cy) <= 24 * scale);

            (int TargetX, int TargetY)? ResolveLiveCardCoordinates(string matchedLabel, DateTime scanNow)
            {
                var key = (matchedLabel ?? "").Trim();
                if (string.IsNullOrEmpty(key) || clickedLabels.Contains(key))
                {
                    return null;
                }
                GetWindowRect(hwnd, out var curWr);
                var (liveEls, _, _) = ScanRecentViewElements(hwnd, curWr, scale, submitStartTime, scanNow, excludeFolderName: normalizedFolder);
                var match = liveEls.FirstOrDefault(e => string.Equals(e.Name.Trim(), key, StringComparison.OrdinalIgnoreCase));
                if (match.El == null)
                {
                    return null;
                }
                return (
                    (int)Math.Round(match.Rect.Left + match.Rect.Width / 2.0),
                    (int)Math.Round(match.Rect.Top + match.Rect.Height / 2.0));
            }

            List<(int TargetX, int TargetY, string MatchedLabel, string TierTag)> FindCandidateCardsForTask(
                DownloadTaskItem task,
                bool isBatch,
                bool allowFallbackTiers,
                List<(AutomationElement El, string Name, Rect Rect)> scanContentEls,
                List<(AutomationElement El, string Name, Rect Rect)> scanAllTs,
                List<(AutomationElement El, string Name, Rect Rect)> scanRecentTs,
                DateTime scanNow)
            {
                var candidates = new List<(int TargetX, int TargetY, string MatchedLabel, string TierTag)>();
                var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                bool CanAddCandidate(int x, int y, string label)
                {
                    var key = (label ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(key) || IsForbiddenDownloadLabel(key)) return false;
                    if (IsAlreadyClicked(x, y, key) || seenKeys.Contains(key)) return false;
                    if (candidates.Any(c => Math.Abs(c.TargetX - x) <= 24 * scale && Math.Abs(c.TargetY - y) <= 24 * scale)) return false;
                    return true;
                }

                bool IsFresh(string name, Rect rect, bool allowSameName)
                {
                    var adj = FindAdjacentTimestampName(rect, scanAllTs, scale);
                    if (!string.IsNullOrEmpty(adj))
                    {
                        if (!IsSavedAtOrAfter(adj, submitStartTime, scanNow)) return false;
                        if (!allowSameName && beforeRecentNames != null && beforeRecentNames.Contains(name)) return false;
                        return true;
                    }
                    if (beforeRecentNames != null && beforeRecentNames.Contains(name)) return false;
                    return true;
                }

                bool IsClaimedByOtherOrConflictingEpisode(string label)
                {
                    if (!isBatch)
                    {
                        if (HasConflictingEpisodeNumber(label, task)) return true;
                        if (pending.Any(other => other != task && MatchesPikPakItemName(label, other))) return true;
                    }
                    return false;
                }

                // Tier 1: Direct title/folder token match strictly filtered by submitStartTime + beforeRecentNames
                foreach (var c in scanContentEls)
                {
                    var x = (int)Math.Round(c.Rect.Left + c.Rect.Width / 2.0);
                    var y = (int)Math.Round(c.Rect.Top + c.Rect.Height / 2.0);
                    if (MatchesPikPakItemName(c.Name, task) &&
                        IsFresh(c.Name, c.Rect, allowSameName: true) &&
                        CanAddCandidate(x, y, c.Name))
                    {
                        seenKeys.Add(c.Name.Trim());
                        candidates.Add((x, y, c.Name, "Tier-1"));
                        if (!isBatch) break;
                    }
                }

                if (!allowFallbackTiers)
                {
                    return candidates;
                }

                // Tier 2: Newly appeared items compared to beforeRecentNames snapshot (works even when target folder started empty!)
                var canUseBeforeSnapshot = beforeRecentNames != null &&
                                           (beforeRecentNames.Count > 0 || (inTargetFolder && beforeSnapshotInTargetFolder));
                if ((isBatch || candidates.Count == 0) && canUseBeforeSnapshot)
                {
                    foreach (var c in scanContentEls)
                    {
                        if (beforeRecentNames!.Contains(c.Name)) continue;
                        if (IsClaimedByOtherOrConflictingEpisode(c.Name)) continue;
                        if (tasks.Count > 1 && !MatchesPikPakItemName(c.Name, task) && candidates.Count > 0) continue;
                        var x = (int)Math.Round(c.Rect.Left + c.Rect.Width / 2.0);
                        var y = (int)Math.Round(c.Rect.Top + c.Rect.Height / 2.0);
                        if (IsFresh(c.Name, c.Rect, allowSameName: false) && CanAddCandidate(x, y, c.Name))
                        {
                            seenKeys.Add(c.Name.Trim());
                            candidates.Add((x, y, c.Name, "Tier-2"));
                            if (!isBatch) break;
                        }
                    }
                }

                // Tier 3: Strictly post-submit timestamp element -> pick valid file/folder title directly above it
                if ((isBatch || candidates.Count == 0) && scanRecentTs.Count > 0)
                {
                    foreach (var ts in scanRecentTs)
                    {
                        var tsCenterX = ts.Rect.Left + ts.Rect.Width / 2.0;
                        var fileEl = scanContentEls
                            .Where(f =>
                            {
                                var dy = ts.Rect.Top - f.Rect.Bottom;
                                var horizOverlap = f.Rect.Left <= ts.Rect.Right + 20 * scale && f.Rect.Right >= ts.Rect.Left - 20 * scale;
                                var dx = Math.Abs((f.Rect.Left + f.Rect.Width / 2.0) - tsCenterX);
                                if (dy < -10 * scale || dy > 65 * scale) return false;
                                if (!horizOverlap && dx > 140 * scale) return false;
                                if (beforeRecentNames != null && beforeRecentNames.Contains(f.Name) && !MatchesPikPakItemName(f.Name, task))
                                {
                                    return false;
                                }
                                if (IsClaimedByOtherOrConflictingEpisode(f.Name))
                                {
                                    return false;
                                }
                                var fx = (int)Math.Round(f.Rect.Left + f.Rect.Width / 2.0);
                                var fy = (int)Math.Round(f.Rect.Top + f.Rect.Height / 2.0);
                                return CanAddCandidate(fx, fy, f.Name);
                            })
                            .OrderBy(f => Math.Abs((f.Rect.Left + f.Rect.Width / 2.0) - tsCenterX) + Math.Max(0, ts.Rect.Top - f.Rect.Bottom))
                            .FirstOrDefault();

                        if (fileEl.El != null)
                        {
                            var fx = (int)Math.Round(fileEl.Rect.Left + fileEl.Rect.Width / 2.0);
                            var fy = (int)Math.Round(fileEl.Rect.Top + fileEl.Rect.Height / 2.0);
                            if (CanAddCandidate(fx, fy, fileEl.Name))
                            {
                                seenKeys.Add(fileEl.Name.Trim());
                                candidates.Add((fx, fy, fileEl.Name, $"Tier-3 ({ts.Name})"));
                                if (!isBatch) break;
                            }
                        }
                    }
                }

                return candidates;
            }

            async Task<bool> TriggerContextDownloadAsync(int targetX, int targetY, string matchedLabel)
            {
                if (string.IsNullOrWhiteSpace(matchedLabel) || IsForbiddenDownloadLabel(matchedLabel))
                {
                    LogDiag($"Blocked forbidden target '{matchedLabel}' at ({targetX},{targetY}).");
                    return false;
                }

                // Guarded modal cleanup: only click if a real download confirmation modal is actually open
                if (await TryConfirmDownloadModalAsync(hwnd, scale, previousForeground, ct).ConfigureAwait(false))
                {
                    sawConfirmDialog = true;
                }

                EnsureWindowReadyInBackground(hwnd, previousForeground);
                BackgroundRightClickScreenPoint(hwnd, targetX, targetY);
                KeepPikPakInBackground(hwnd, previousForeground);
                await Task.Delay(600, ct).ConfigureAwait(false);

                GetWindowRect(hwnd, out var curRect);
                var dlMenu = FindContextMenuDownloadElement(hwnd, curRect, scale, targetX, targetY);
                if (dlMenu == null)
                {
                    // Retry right-click once in case the first click only dismissed an existing popup or focused the card
                    await Task.Delay(250, ct).ConfigureAwait(false);
                    BackgroundRightClickScreenPoint(hwnd, targetX, targetY);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(550, ct).ConfigureAwait(false);
                    GetWindowRect(hwnd, out curRect);
                    dlMenu = FindContextMenuDownloadElement(hwnd, curRect, scale, targetX, targetY);
                }

                if (dlMenu != null && InvokeOrClickElement(dlMenu.Value.WindowHwnd, dlMenu.Value.Element))
                {
                    KeepPikPakInBackground(hwnd, previousForeground);
                    clickedCoordsThisRound.Add((targetX, targetY));
                    clickedLabels.Add(matchedLabel.Trim());

                    var maxConfirmPolls = sawConfirmDialog ? 7 : 5;
                    for (var cPoll = 0; cPoll < maxConfirmPolls; cPoll++)
                    {
                        await Task.Delay(400, ct).ConfigureAwait(false);
                        if (await TryConfirmDownloadModalAsync(hwnd, scale, previousForeground, ct).ConfigureAwait(false))
                        {
                            sawConfirmDialog = true;
                            break;
                        }
                    }

                    return true;
                }

                LogDiag($"Right-clicked '{matchedLabel}' at ({targetX},{targetY}) in background, but no context download item found.");
                return false;
            }

            // Single-episode Pass 1: Tier-1 strict title + episode match ONLY, resolving live card coordinates right before clicking
            foreach (var task in pending.Where(t => !IsBatchCollectionTask(t)).ToList())
            {
                ct.ThrowIfCancellationRequested();
                var singleCandidates = FindCandidateCardsForTask(task, false, allowFallbackTiers: false, contentEls, allTimestampEls, recentTimestampEls, now);
                if (singleCandidates.Count == 0) continue;

                var hit = singleCandidates[0];
                var liveCoords = ResolveLiveCardCoordinates(hit.MatchedLabel, DateTime.Now);
                var clickX = liveCoords?.TargetX ?? hit.TargetX;
                var clickY = liveCoords?.TargetY ?? hit.TargetY;
                if (IsAlreadyClicked(clickX, clickY, hit.MatchedLabel)) continue;

                LogDiag($"{hit.TierTag} fresh match: '{hit.MatchedLabel}' at ({clickX},{clickY})");
                if (await TriggerContextDownloadAsync(clickX, clickY, hit.MatchedLabel).ConfigureAwait(false))
                {
                    pending.Remove(task);
                    triggeredItems.Add((task, hit.MatchedLabel.Trim()));
                    onTaskUpdate(task, "已触发下载到设备", 100, $"已在「{viewLabel}」定位「{hit.MatchedLabel}」并后台点击下载");
                }
            }

            // Refresh scan before Pass 2 / batch so newly shifted card positions are reflected
            if (pending.Count > 0)
            {
                GetWindowRect(hwnd, out winRect);
                now = DateTime.Now;
                (contentEls, allTimestampEls, recentTimestampEls) =
                    ScanRecentViewElements(hwnd, winRect, scale, submitStartTime, now, excludeFolderName: normalizedFolder);
            }

            // Single-episode Pass 2: Tier-2 / Tier-3 fallback ONLY for remaining unmatched tasks (blocked from stealing other episodes)
            foreach (var task in pending.Where(t => !IsBatchCollectionTask(t)).ToList())
            {
                ct.ThrowIfCancellationRequested();
                var fallbackCandidates = FindCandidateCardsForTask(task, false, allowFallbackTiers: true, contentEls, allTimestampEls, recentTimestampEls, now);
                if (fallbackCandidates.Count == 0) continue;

                var hit = fallbackCandidates[0];
                var liveCoords = ResolveLiveCardCoordinates(hit.MatchedLabel, DateTime.Now);
                var clickX = liveCoords?.TargetX ?? hit.TargetX;
                var clickY = liveCoords?.TargetY ?? hit.TargetY;
                if (IsAlreadyClicked(clickX, clickY, hit.MatchedLabel)) continue;

                LogDiag($"{hit.TierTag} fallback match: '{hit.MatchedLabel}' at ({clickX},{clickY})");
                if (await TriggerContextDownloadAsync(clickX, clickY, hit.MatchedLabel).ConfigureAwait(false))
                {
                    pending.Remove(task);
                    triggeredItems.Add((task, hit.MatchedLabel.Trim()));
                    onTaskUpdate(task, "已触发下载到设备", 100, $"已在「{viewLabel}」定位「{hit.MatchedLabel}」并后台点击下载");
                }
            }

            // Batch/collection tasks: folder-first or loose episode files with live coordinate resolution
            foreach (var task in pending.Where(t => IsBatchCollectionTask(t)).ToList())
            {
                ct.ThrowIfCancellationRequested();

                // Batch/collection handling: prefer clicking the wrapper folder once if present; otherwise download all loose episode files
                var scanEls = contentEls;
                var scanAll = allTimestampEls;
                var scanRecent = recentTimestampEls;
                var scanTime = now;
                var clickedFolderThisTask = false;
                var batchClicksThisRound = 0;

                for (var scrollPass = 0; scrollPass < 6; scrollPass++)
                {
                    var batchCandidates = FindCandidateCardsForTask(task, true, allowFallbackTiers: true, scanEls, scanAll, scanRecent, scanTime);
                    if (batchCandidates.Count == 0) break;

                    // Folder-first: when saving a collection creates a wrapper folder, 1 click on the folder downloads the whole collection
                    var folderCandidates = batchCandidates
                        .Where(c => !LooksLikeMediaOrSubtitleFileName(c.MatchedLabel))
                        .OrderByDescending(c => MatchesPikPakItemName(c.MatchedLabel, task) ? 1 : 0)
                        .ThenByDescending(c => Regex.IsMatch(c.MatchedLabel, @"\d{1,3}\s*[-~～]\s*\d{1,3}|合集|全集", RegexOptions.IgnoreCase) ? 1 : 0)
                        .ToList();

                    if (folderCandidates.Count > 0 && batchTriggeredCounts.GetValueOrDefault(task, 0) == 0)
                    {
                        var folderHit = folderCandidates[0];
                        var liveFolder = ResolveLiveCardCoordinates(folderHit.MatchedLabel, DateTime.Now);
                        var folderX = liveFolder?.TargetX ?? folderHit.TargetX;
                        var folderY = liveFolder?.TargetY ?? folderHit.TargetY;
                        if (!IsAlreadyClicked(folderX, folderY, folderHit.MatchedLabel))
                        {
                            LogDiag($"Batch folder-first {folderHit.TierTag} match: '{folderHit.MatchedLabel}' at ({folderX},{folderY})");
                            if (await TriggerContextDownloadAsync(folderX, folderY, folderHit.MatchedLabel).ConfigureAwait(false))
                            {
                                batchTriggeredCounts[task] = 1;
                                triggeredItems.Add((task, folderHit.MatchedLabel.Trim()));
                                clickedFolderThisTask = true;
                                batchClicksThisRound++;
                                pending.Remove(task);
                                onTaskUpdate(task, "已触发下载到设备", 100, $"已在「{viewLabel}」定位合集文件夹「{folderHit.MatchedLabel}」并后台点击下载");
                            }
                        }
                        break;
                    }

                    var passClicks = 0;
                    foreach (var hit in batchCandidates)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (triggeredItems.Count(t => t.Task == task) >= 60) break;

                        var liveHit = ResolveLiveCardCoordinates(hit.MatchedLabel, DateTime.Now);
                        var hitX = liveHit?.TargetX ?? hit.TargetX;
                        var hitY = liveHit?.TargetY ?? hit.TargetY;
                        if (IsAlreadyClicked(hitX, hitY, hit.MatchedLabel)) continue;

                        LogDiag($"Batch loose-file {hit.TierTag} match: '{hit.MatchedLabel}' at ({hitX},{hitY})");
                        if (await TriggerContextDownloadAsync(hitX, hitY, hit.MatchedLabel).ConfigureAwait(false))
                        {
                            passClicks++;
                            batchClicksThisRound++;
                            var cnt = batchTriggeredCounts.GetValueOrDefault(task, 0) + 1;
                            batchTriggeredCounts[task] = cnt;
                            triggeredItems.Add((task, hit.MatchedLabel.Trim()));
                            onTaskUpdate(task, $"已触发合集下载 ({cnt} 项)", 95, $"已在「{viewLabel}」依次触发「{hit.MatchedLabel}」");
                        }
                    }

                    if (passClicks == 0 || triggeredItems.Count(t => t.Task == task) >= 60) break;

                    // Scroll content area down to reveal any remaining loose episode files of the collection
                    GetWindowRect(hwnd, out winRect);
                    var scrollX = (int)Math.Round(winRect.Left + Math.Max(320 * scale, (winRect.Right - winRect.Left) * 0.55));
                    var scrollY = (int)Math.Round(winRect.Top + Math.Max(260 * scale, (winRect.Bottom - winRect.Top) * 0.55));
                    BackgroundScrollAtScreenPoint(hwnd, scrollX, scrollY, -420);
                    await Task.Delay(120, ct).ConfigureAwait(false);
                    BackgroundScrollAtScreenPoint(hwnd, scrollX, scrollY, -420);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(450, ct).ConfigureAwait(false);

                    scanTime = DateTime.Now;
                    (scanEls, scanAll, scanRecent) = ScanRecentViewElements(
                        hwnd, winRect, scale, submitStartTime, scanTime, excludeFolderName: normalizedFolder);
                }

                if (!clickedFolderThisTask && batchClicksThisRound > 0)
                {
                    var totalForBatch = batchTriggeredCounts.GetValueOrDefault(task, 0);
                    if (totalForBatch == 1)
                    {
                        await Task.Delay(1200, ct).ConfigureAwait(false);
                        GetWindowRect(hwnd, out winRect);
                        var checkTime = DateTime.Now;
                        var (checkEls, checkAllTs, checkRecentTs) = ScanRecentViewElements(
                            hwnd, winRect, scale, submitStartTime, checkTime, excludeFolderName: normalizedFolder);
                        var more = FindCandidateCardsForTask(task, true, allowFallbackTiers: true, checkEls, checkAllTs, checkRecentTs, checkTime);
                        if (more.Count == 0)
                        {
                            pending.Remove(task);
                            onTaskUpdate(task, "已触发下载到设备", 100, $"已在「{viewLabel}」触发合集下载（1 项）");
                        }
                    }
                    else if (totalForBatch >= 2)
                    {
                        pending.Remove(task);
                        onTaskUpdate(task, "已触发下载到设备", 100, $"已在「{viewLabel}」触发合集全部 {totalForBatch} 个文件下载");
                    }
                }
            }

            if (pending.Count > 0 && round < 9)
            {
                await Task.Delay(3500, ct).ConfigureAwait(false);
            }
        }

        foreach (var task in pending)
        {
            var triggeredForTask = batchTriggeredCounts.GetValueOrDefault(task, 0);
            if (triggeredForTask > 0)
            {
                onTaskUpdate(task, "已触发下载到设备", 100, $"已触发 {triggeredForTask} 项合集文件下载到设备");
            }
            else
            {
                onTaskUpdate(task, "已存云端", 75, "云盘已提交，请在 最近保存 中查看并右键下载到设备");
            }
        }

        return triggeredItems;
    }

    private static async Task DismissModalCancelOrEscapeAsync(
        IntPtr hwnd,
        RECT winRect,
        double scale,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        var cancelBtn = FindUiaElementByName(
            hwnd,
            new[] { "取消", "Cancel" },
            (el, r) => el.Current.ControlType == ControlType.Button && r.Left >= winRect.Left + 180 * scale);

        if (cancelBtn == null || (!TryInvokeUiaElement(cancelBtn) && !InvokeOrClickElement(hwnd, cancelBtn)))
        {
            BackgroundSendKey(hwnd, VK_ESCAPE, 0x01);
        }

        KeepPikPakInBackground(hwnd, previousForeground);
        await Task.Delay(350, ct).ConfigureAwait(false);
    }

    private static async Task DismissUnexpectedModalIfOpenAsync(
        IntPtr hwnd,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        GetWindowRect(hwnd, out var winRect);
        var scale = GetDpiScale(hwnd);
        var texts = CollectVisibleContentTexts(hwnd, winRect, scale);
        var kind = ClassifyModalDialog(texts);

        if (kind == "trash")
        {
            LogDiag("TrashFiles dialog still closing; waiting up to 3s before next cleanup step.");
            for (var wait = 0; wait < 9; wait++)
            {
                await Task.Delay(350, ct).ConfigureAwait(false);
                KeepPikPakInBackground(hwnd, previousForeground);
                GetWindowRect(hwnd, out winRect);
                if (ClassifyModalDialog(CollectVisibleContentTexts(hwnd, winRect, scale)) != "trash")
                {
                    await Task.Delay(300, ct).ConfigureAwait(false);
                    return;
                }
            }
            LogDiag("TrashFiles dialog still open after 3s wait; dismissing before continuing.");
            await DismissModalCancelOrEscapeAsync(hwnd, winRect, scale, previousForeground, ct).ConfigureAwait(false);
            return;
        }

        var hasCancelBtn = FindUiaElementByName(
            hwnd,
            new[] { "取消", "Cancel" },
            (el, r) => el.Current.ControlType == ControlType.Button && r.Left >= winRect.Left + 180 * scale) != null;

        if (kind is "rename" or "permanent_delete" || (hasCancelBtn && kind != "trash"))
        {
            LogDiag($"Dismissing unexpected modal before cleanup step (kind={kind}, hasCancel={hasCancelBtn}).");
            await DismissModalCancelOrEscapeAsync(hwnd, winRect, scale, previousForeground, ct).ConfigureAwait(false);
        }
    }

    private static async Task<bool> ConfirmTrashDialogIfPresentAsync(
        IntPtr hwnd,
        IntPtr previousForeground,
        CancellationToken ct)
    {
        string[] confirmBtnNames =
        {
            "删除", "移入回收站", "移至回收站", "放入回收站", "确认删除", "确认", "确定",
            "Delete", "Move to trash", "Move to Trash", "Confirm", "OK"
        };

        bool TryClickTrashConfirmButton(RECT winRect, double scale)
        {
            var wins = FindAllVisiblePikPakWindows(20, 20)
                .OrderBy(w => w == hwnd ? 1 : 0)
                .ToList();

            foreach (var win in wins)
            {
                var isMain = win == hwnd;
                var confirmBtn = FindUiaElementByName(
                    win,
                    confirmBtnNames,
                    (el, r) =>
                    {
                        if (el.Current.ControlType != ControlType.Button) return false;
                        var nm = (el.Current.Name ?? "").Trim();
                        if (ContextMenuDeleteExcludeSubstrings.Any(ex => nm.Contains(ex, StringComparison.OrdinalIgnoreCase)))
                        {
                            return false;
                        }
                        if (isMain && r.Left < winRect.Left + 180 * scale) return false;
                        return confirmBtnNames.Any(c => string.Equals(nm, c, StringComparison.OrdinalIgnoreCase));
                    });

                if (confirmBtn != null && InvokeOrClickElement(win, confirmBtn))
                {
                    KeepPikPakInBackground(hwnd, previousForeground);
                    LogDiag($"Clicked TrashFiles confirm UIA button '{confirmBtn.Current.Name}'.");
                    return true;
                }
            }

            return false;
        }

        for (var poll = 0; poll < 6; poll++)
        {
            await Task.Delay(400, ct).ConfigureAwait(false);
            KeepPikPakInBackground(hwnd, previousForeground);
            GetWindowRect(hwnd, out var winRect);
            var scale = GetDpiScale(hwnd);

            var kind = ClassifyModalDialog(CollectVisibleContentTexts(hwnd, winRect, scale));
            if (kind is "rename" or "permanent_delete")
            {
                LogDiag($"Blocked confirmation on unsafe/unexpected modal (kind={kind}); dismissing instead.");
                await DismissModalCancelOrEscapeAsync(hwnd, winRect, scale, previousForeground, ct).ConfigureAwait(false);
                return false;
            }

            if (kind != "trash")
            {
                continue;
            }

            var clicked = TryClickTrashConfirmButton(winRect, scale);
            if (!clicked)
            {
                var blueBtn = FindPikPakBlueButtonOnScreen(hwnd, sidebarOnly: false);
                if (blueBtn != null)
                {
                    BackgroundClickScreenPoint(hwnd, blueBtn.Value.ScreenX, blueBtn.Value.ScreenY);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    LogDiag("Clicked TrashFiles confirm dialog via blue button fallback.");
                    clicked = true;
                }
            }

            if (!clicked) continue;

            for (var waitIdx = 0; waitIdx < 18; waitIdx++)
            {
                await Task.Delay(350, ct).ConfigureAwait(false);
                KeepPikPakInBackground(hwnd, previousForeground);
                GetWindowRect(hwnd, out winRect);
                var afterKind = ClassifyModalDialog(CollectVisibleContentTexts(hwnd, winRect, scale));
                if (afterKind != "trash")
                {
                    // Allow folder grid to remove the deleted card before next step
                    await Task.Delay(450, ct).ConfigureAwait(false);
                    return true;
                }

                if (waitIdx == 5)
                {
                    if (TryClickTrashConfirmButton(winRect, scale))
                    {
                        LogDiag("TrashFiles dialog still open at ~2.1s; retried enabled confirm button once.");
                    }
                    else
                    {
                        LogDiag("TrashFiles dialog still closing/loading at ~2.1s; waiting for API completion.");
                    }
                }
            }

            LogDiag("TrashFiles dialog remained open after ~6.3s async wait.");
            return false;
        }

        LogDiag("No verified TrashFiles confirmation dialog appeared.");
        return false;
    }

    private static async Task<(bool Ok, string Message)> WaitForDeviceDownloadsCompleteAsync(
        IntPtr hwnd,
        IntPtr previousForeground,
        Action<string> onGlobalStatus,
        CancellationToken ct)
    {
        async Task<bool> NavigateToDownloadingTabAsync()
        {
            EnsureWindowReadyInBackground(hwnd, previousForeground);
            GetWindowRect(hwnd, out var rect);
            var sc = GetDpiScale(hwnd);

            var downloadsNavBtn = FindUiaElementByName(
                hwnd,
                new[] { "PC 上的下载", "Downloads" },
                (el, r) => r.Left < rect.Left + 195 * sc && r.Top >= rect.Top + 70 * sc);

            if (downloadsNavBtn == null || !InvokeOrClickElement(hwnd, downloadsNavBtn))
            {
                return false;
            }

            KeepPikPakInBackground(hwnd, previousForeground);
            await Task.Delay(600, ct).ConfigureAwait(false);

            GetWindowRect(hwnd, out rect);
            var downloadingTab = FindUiaElementByName(
                hwnd,
                new[] { "下载中", "Downloading" },
                (el, r) => r.Left >= rect.Left + 160 * sc && r.Top >= rect.Top + 60 * sc && r.Top <= rect.Top + 215 * sc);

            if (downloadingTab != null && InvokeOrClickElement(hwnd, downloadingTab))
            {
                KeepPikPakInBackground(hwnd, previousForeground);
                await Task.Delay(500, ct).ConfigureAwait(false);
            }

            return true;
        }

        if (!await NavigateToDownloadingTabAsync().ConfigureAwait(false))
        {
            LogDiag("Cleanup aborted: failed to locate 'PC 上的下载' navigation item.");
            return (false, "未能在 PikPak 左侧导航找到「PC 上的下载」，已跳过网盘清理");
        }

        // Let newly triggered transfers appear in "下载中" before starting idle checks
        await Task.Delay(1500, ct).ConfigureAwait(false);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var maxWait = TimeSpan.FromHours(2);
        var sawActive = false;
        var consecutiveIdle = 0;
        var failedOrPausedStreak = 0;
        var wrongOrUncertainStreak = 0;
        var lastLoggedState = "";
        var pollIndex = 0;

        while (sw.Elapsed < maxWait)
        {
            ct.ThrowIfCancellationRequested();
            KeepPikPakInBackground(hwnd, previousForeground);
            GetWindowRect(hwnd, out var winRect);
            var scale = GetDpiScale(hwnd);

            var visibleTexts = CollectVisibleContentTexts(hwnd, winRect, scale);
            var (state, detail) = EvaluateDeviceDownloadQueueState(visibleTexts);
            if (state != lastLoggedState || pollIndex % 10 == 0)
            {
                var sample = string.Join(" | ", visibleTexts
                    .Select(t => (t ?? "").Trim())
                    .Where(t => !string.IsNullOrEmpty(t) && !DownloadQueueChromeLabels.Contains(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(8));
                LogDiag($"Download queue poll #{pollIndex + 1} at {sw.Elapsed.TotalSeconds:F0}s: state={state} ({detail}), texts={visibleTexts.Count}, sample=[{sample}]");
                lastLoggedState = state;
            }
            pollIndex++;

            onGlobalStatus($"正在等待 PikPak 下载到本地完成（{detail}，已等待 {(int)sw.Elapsed.TotalSeconds} 秒）...");

            if (state == "active")
            {
                sawActive = true;
                consecutiveIdle = 0;
                failedOrPausedStreak = 0;
                wrongOrUncertainStreak = 0;
            }
            else if (state == "idle")
            {
                consecutiveIdle++;
                failedOrPausedStreak = 0;
                wrongOrUncertainStreak = 0;

                if (consecutiveIdle == 2)
                {
                    var tabEl = FindUiaElementByName(
                        hwnd,
                        new[] { "下载中", "Downloading" },
                        (el, r) => r.Left >= winRect.Left + 160 * scale && r.Top >= winRect.Top + 60 * scale && r.Top <= winRect.Top + 215 * scale);
                    if (tabEl != null && InvokeOrClickElement(hwnd, tabEl))
                    {
                        KeepPikPakInBackground(hwnd, previousForeground);
                        await Task.Delay(500, ct).ConfigureAwait(false);
                    }
                }

                if (sawActive && consecutiveIdle >= 3)
                {
                    LogDiag($"Device download queue confirmed idle after {sw.Elapsed.TotalSeconds:F1}s (sawActive=True).");
                    return (true, "全部设备下载已完成");
                }

                if (!sawActive && sw.Elapsed.TotalSeconds >= 20 && consecutiveIdle >= 5)
                {
                    LogDiag($"Cleanup aborted: never observed active download in 下载中 after {sw.Elapsed.TotalSeconds:F1}s.");
                    return (false, "未在「下载中」检测到进行中的下载任务，已跳过自动清理以免误删");
                }
            }
            else if (state is "wrong_view" or "uncertain")
            {
                consecutiveIdle = 0;
                wrongOrUncertainStreak++;
                if (wrongOrUncertainStreak % 2 == 1)
                {
                    await NavigateToDownloadingTabAsync().ConfigureAwait(false);
                }

                if (wrongOrUncertainStreak >= 8)
                {
                    LogDiag($"Cleanup aborted due to persistent queue state '{state}': {detail}");
                    return (false, $"{detail}，已跳过自动清理以免误删");
                }
            }
            else
            {
                consecutiveIdle = 0;
                failedOrPausedStreak++;
                if (failedOrPausedStreak >= 5)
                {
                    LogDiag($"Cleanup aborted due to persistent queue state '{state}': {detail}");
                    return (false, $"{detail}，已停止自动清理网盘以免误删");
                }
            }

            await Task.Delay(4000, ct).ConfigureAwait(false);
        }

        return (false, "等待设备下载完成超时，已取消网盘清理");
    }

    private static async Task<int> MoveCloudItemsToRecycleBinAsync(
        IntPtr hwnd,
        List<(DownloadTaskItem Task, string MatchedLabel)> triggeredItems,
        DateTime submitStartTime,
        string? cloudFolderName,
        IntPtr previousForeground,
        Action<string> onGlobalStatus,
        Action<DownloadTaskItem, string, double, string> onTaskUpdate,
        CancellationToken ct)
    {
        GetWindowRect(hwnd, out var winRect);
        var scale = GetDpiScale(hwnd);
        var normalizedFolder = NormalizeCloudFolderName(cloudFolderName);
        var pending = new List<(DownloadTaskItem Task, string MatchedLabel)>(triggeredItems);
        var attemptedLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var movedCount = 0;

        bool MatchesExactCard((AutomationElement El, string Name, Rect Rect) c, string label, List<(AutomationElement El, string Name, Rect Rect)> allTs, DateTime now)
        {
            if (!string.Equals(c.Name.Trim(), label.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            var adjTs = FindAdjacentTimestampName(c.Rect, allTs, scale);
            return string.IsNullOrEmpty(adjTs) || IsSavedAtOrAfter(adjTs, submitStartTime, now.AddMinutes(2));
        }

        for (var round = 0; round < 10 && pending.Count > 0; round++)
        {
            ct.ThrowIfCancellationRequested();
            var inFolder = await NavigateToCloudFolderViewAsync(hwnd, normalizedFolder, forceRefresh: true, previousForeground, ct).ConfigureAwait(false);
            var viewLabel = inFolder ? normalizedFolder : "最近保存";
            await DismissUnexpectedModalIfOpenAsync(hwnd, previousForeground, ct).ConfigureAwait(false);

            // Wait for target cloud folder cards (or confirmed empty-folder notice) to render before scanning
            var gridLoaded = false;
            var lastLoadedEls = new List<(AutomationElement El, string Name, Rect Rect)>();
            var lastLoadedTs = new List<(AutomationElement El, string Name, Rect Rect)>();
            var lastLoadedTime = DateTime.Now;

            for (var loadPoll = 0; loadPoll < 8; loadPoll++)
            {
                GetWindowRect(hwnd, out winRect);
                lastLoadedTime = DateTime.Now;
                (lastLoadedEls, lastLoadedTs, _) = ScanRecentViewElements(
                    hwnd, winRect, scale, submitStartTime, lastLoadedTime, excludeFolderName: normalizedFolder);

                if (lastLoadedEls.Any(c => pending.Any(p => MatchesExactCard(c, p.MatchedLabel, lastLoadedTs, lastLoadedTime))))
                {
                    gridLoaded = true;
                    LogDiag($"Cleanup round {round + 1}: {viewLabel} grid ready ({lastLoadedEls.Count} items, loadPoll={loadPoll + 1}).");
                    break;
                }

                if (round > 0)
                {
                    var pageTexts = CollectVisibleContentTexts(hwnd, winRect, scale);
                    var hasEmptyMarker = pageTexts.Any(t =>
                        t.Contains("暂无文件内容", StringComparison.OrdinalIgnoreCase) ||
                        t.Contains("暂无", StringComparison.OrdinalIgnoreCase) ||
                        t.Contains("No files", StringComparison.OrdinalIgnoreCase));
                    if (hasEmptyMarker)
                    {
                        gridLoaded = true;
                        LogDiag($"Cleanup round {round + 1}: {viewLabel} confirmed empty via placeholder.");
                        break;
                    }
                }

                if (loadPoll < 7)
                {
                    await Task.Delay(500, ct).ConfigureAwait(false);
                }
            }

            if (round > 0 && !gridLoaded && lastLoadedEls.Count > 0)
            {
                gridLoaded = true;
            }

            // Reconcile any previously attempted items that finished deleting asynchronously and vanished from the grid
            if (round > 0 && gridLoaded)
            {
                foreach (var item in pending.ToList())
                {
                    if (attemptedLabels.Contains(item.MatchedLabel) &&
                        !lastLoadedEls.Any(c => MatchesExactCard(c, item.MatchedLabel, lastLoadedTs, lastLoadedTime)))
                    {
                        pending.Remove(item);
                        movedCount++;
                        LogDiag($"Reconciled late deletion for '{item.MatchedLabel}' ({movedCount}/{triggeredItems.Count}).");
                        onTaskUpdate(item.Task, "已移入回收站", 100, $"本地下载已完成，已将「{item.MatchedLabel}」移入 PikPak 回收站");
                    }
                }
                if (pending.Count == 0) break;
            }

            var skippedThisRound = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var maxSteps = pending.Count * 2 + 2;

            for (var step = 0; step < maxSteps && pending.Count > 0; step++)
            {
                ct.ThrowIfCancellationRequested();
                var current = pending.FirstOrDefault(p => !skippedThisRound.Contains(p.MatchedLabel));
                if (current.Task == null) break;

                await DismissUnexpectedModalIfOpenAsync(hwnd, previousForeground, ct).ConfigureAwait(false);

                GetWindowRect(hwnd, out winRect);
                var now = DateTime.Now;
                var (contentEls, allTimestampEls, _) = ScanRecentViewElements(
                    hwnd, winRect, scale, submitStartTime, now, excludeFolderName: normalizedFolder);

                // Strict exact label match + post-submit timestamp guard so unrelated cloud files are never moved
                var targetCard = contentEls.FirstOrDefault(c => MatchesExactCard(c, current.MatchedLabel, allTimestampEls, now));
                if (targetCard.El == null)
                {
                    var sample = string.Join(" | ", contentEls.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Take(6));
                    LogDiag($"Cleanup round {round + 1}: exact item '{current.MatchedLabel}' not currently visible in {viewLabel} (scanned={contentEls.Count}, sample=[{sample}]).");
                    skippedThisRound.Add(current.MatchedLabel);
                    continue;
                }

                var cx = (int)Math.Round(targetCard.Rect.Left + targetCard.Rect.Width / 2.0);
                var cy = (int)Math.Round(targetCard.Rect.Top + targetCard.Rect.Height / 2.0);
                onGlobalStatus($"正在将「{current.MatchedLabel}」移入 PikPak 回收站...");

                BackgroundRightClickScreenPoint(hwnd, cx, cy);
                KeepPikPakInBackground(hwnd, previousForeground);
                await Task.Delay(650, ct).ConfigureAwait(false);

                var delMenu = FindContextMenuDeleteElement(hwnd, winRect, scale, cx, cy);
                if (delMenu == null)
                {
                    BackgroundSendKey(hwnd, VK_ESCAPE, 0x01);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(250, ct).ConfigureAwait(false);
                    BackgroundRightClickScreenPoint(hwnd, cx, cy);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(650, ct).ConfigureAwait(false);
                    delMenu = FindContextMenuDeleteElement(hwnd, winRect, scale, cx, cy);
                }

                var confirmed = false;
                if (delMenu != null && InvokeOrClickElement(delMenu.Value.WindowHwnd, delMenu.Value.Element))
                {
                    attemptedLabels.Add(current.MatchedLabel);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    confirmed = await ConfirmTrashDialogIfPresentAsync(hwnd, previousForeground, ct).ConfigureAwait(false);
                }
                else
                {
                    LogDiag($"Cleanup fallback: context menu lacked '删除' for '{current.MatchedLabel}'; selecting card and sending [Delete].");
                    BackgroundSendKey(hwnd, VK_ESCAPE, 0x01);
                    await Task.Delay(200, ct).ConfigureAwait(false);
                    BackgroundClickScreenPoint(hwnd, cx, cy);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    await Task.Delay(250, ct).ConfigureAwait(false);
                    attemptedLabels.Add(current.MatchedLabel);
                    BackgroundSendKey(hwnd, VK_DELETE, 0x53, isExtended: true);
                    KeepPikPakInBackground(hwnd, previousForeground);
                    confirmed = await ConfirmTrashDialogIfPresentAsync(hwnd, previousForeground, ct).ConfigureAwait(false);
                }

                if (!confirmed && attemptedLabels.Contains(current.MatchedLabel))
                {
                    await Task.Delay(600, ct).ConfigureAwait(false);
                    GetWindowRect(hwnd, out winRect);
                    var nowAfter = DateTime.Now;
                    var (afterEls, afterTs, _) = ScanRecentViewElements(
                        hwnd, winRect, scale, submitStartTime, nowAfter, excludeFolderName: normalizedFolder);
                    if (!afterEls.Any(c => MatchesExactCard(c, current.MatchedLabel, afterTs, nowAfter)))
                    {
                        confirmed = true;
                        LogDiag($"Verified '{current.MatchedLabel}' disappeared from {viewLabel} after late-finishing delete.");
                    }
                }

                if (confirmed)
                {
                    pending.Remove(current);
                    movedCount++;
                    LogDiag($"Moved cloud item '{current.MatchedLabel}' to PikPak recycle bin ({movedCount}/{triggeredItems.Count}).");
                    onTaskUpdate(current.Task, "已移入回收站", 100, $"本地下载已完成，已将「{current.MatchedLabel}」移入 PikPak 回收站");
                    await Task.Delay(650, ct).ConfigureAwait(false);
                }
                else
                {
                    LogDiag($"Failed to confirm recycle-bin move for '{current.MatchedLabel}'; dismissing any modal and retrying next round.");
                    await DismissUnexpectedModalIfOpenAsync(hwnd, previousForeground, ct).ConfigureAwait(false);
                    skippedThisRound.Add(current.MatchedLabel);
                }
            }
        }

        return movedCount;
    }

    private static async Task<(bool Ok, int MovedCount, string Summary)> RunPostDownloadCloudCleanupAsync(
        IntPtr hwnd,
        List<(DownloadTaskItem Task, string MatchedLabel)> triggeredItems,
        DateTime submitStartTime,
        string? cloudFolderName,
        IntPtr previousForeground,
        Action<string> onGlobalStatus,
        Action<DownloadTaskItem, string, double, string> onTaskUpdate,
        CancellationToken ct)
    {
        onGlobalStatus($"已触发 {triggeredItems.Count} 项本地下载，正在后台等待全部下载完成后清理网盘...");
        var waitResult = await WaitForDeviceDownloadsCompleteAsync(hwnd, previousForeground, onGlobalStatus, ct).ConfigureAwait(false);
        if (!waitResult.Ok)
        {
            return (false, 0, waitResult.Message);
        }

        onGlobalStatus("本地设备下载已全部完成，正在将本次网盘添加的番剧移入回收站...");
        var movedCount = await MoveCloudItemsToRecycleBinAsync(
            hwnd,
            triggeredItems,
            submitStartTime,
            cloudFolderName,
            previousForeground,
            onGlobalStatus,
            onTaskUpdate,
            ct).ConfigureAwait(false);

        var summary = movedCount >= triggeredItems.Count
            ? $"全部本地下载已完成，已自动将 {movedCount} 项网盘番剧移入回收站"
            : $"本地下载已完成，已将 {movedCount}/{triggeredItems.Count} 项网盘番剧移入回收站";
        return (true, movedCount, summary);
    }

    /// <summary>
    /// Batch-submit all selected magnets via PikPak's "云下载" box silently in the background, then trigger device downloads from the configured folder.
    /// </summary>
    public static async Task<(bool Ok, int DeviceTriggered, bool NeedsAccessibilityRestart, string Summary)> ExecuteBatchCloudAndDeviceDownloadAsync(
        List<DownloadTaskItem> tasks,
        AppConfig cfg,
        Action<string> onGlobalStatus,
        Action<DownloadTaskItem, string, double, string> onTaskUpdate,
        CancellationToken ct)
    {
        if (tasks.Count == 0)
        {
            return (false, 0, false, "没有可推送的任务");
        }

        try
        {
            LogDiag("=== Start ExecuteBatchCloudAndDeviceDownloadAsync (Background) ===", reset: true);
            var previousForeground = GetForegroundWindow();
            var exePath = ResolvePikPakExePath(cfg.PikPakExePath);
            if (string.IsNullOrEmpty(exePath))
            {
                return (false, 0, false, "未检测到本地 PikPak.exe，请在「配置」中设置客户端路径");
            }

            var magnetPayload = BuildBackgroundMagnetPayload(tasks);
            if (string.IsNullOrWhiteSpace(magnetPayload))
            {
                return (false, 0, false, "所选任务没有有效的磁力链接");
            }

            onGlobalStatus("正在后台连接 PikPak...");
            foreach (var t in tasks) onTaskUpdate(t, "正在后台打开云下载...", 20, "");

            var (hwnd, _) = await EnsurePikPakRunningAsync(exePath, previousForeground, ct).ConfigureAwait(false);
            if (hwnd == IntPtr.Zero)
            {
                return (false, 0, false, "未能找到 PikPak 窗口，请确认客户端已正常启动");
            }

            EnsureWindowReadyInBackground(hwnd, previousForeground);
            await Task.Delay(200, ct).ConfigureAwait(false);

            var cloudFolder = NormalizeCloudFolderName(cfg.PikPakCloudFolderName);
            HashSet<string>? beforeRecentNames = null;
            var beforeSnapshotInTargetFolder = false;
            if (cfg.PikPakAutoDownloadToDevice && await TryEnableChromiumUiaAsync(hwnd, ct).ConfigureAwait(false))
            {
                beforeSnapshotInTargetFolder = await NavigateToCloudFolderViewAsync(hwnd, cloudFolder, forceRefresh: false, previousForeground, ct).ConfigureAwait(false);
                beforeRecentNames = CaptureContentItemNames(hwnd);
                LogDiag($"Captured {beforeRecentNames.Count} pre-existing {(beforeSnapshotInTargetFolder ? cloudFolder : "最近保存")} labels.");
            }

            var submitStartTime = DateTime.Now;
            onGlobalStatus("正在后台填入全部磁链...");
            await ClickSidebarCloudDownloadAsync(hwnd, previousForeground, ct).ConfigureAwait(false);
            foreach (var t in tasks) onTaskUpdate(t, "正在后台提交云下载...", 40, "");

            var (submitted, submitFailureReason) = await FocusPasteAndSubmitCloudDownloadAsync(hwnd, magnetPayload, cfg, previousForeground, ct).ConfigureAwait(false);
            if (!submitted)
            {
                var failMsg = string.IsNullOrWhiteSpace(submitFailureReason)
                    ? "已后台填入磁链，但未检测到 PikPak 确认下载按钮，请手动点击下载"
                    : submitFailureReason;
                foreach (var t in tasks)
                {
                    onTaskUpdate(t, "待手动确认", 50, failMsg);
                }
                return (false, 0, false, failMsg);
            }

            foreach (var t in tasks) onTaskUpdate(t, "已提交云下载", 60, "已通过后台云下载提交");

            if (!cfg.PikPakAutoDownloadToDevice)
            {
                return (true, 0, false, $"已在后台向 PikPak 云下载批量提交 {tasks.Count} 条磁链");
            }

            var waitSec = Math.Clamp(cfg.PikPakCloudWaitSeconds, 2, 60);
            for (int s = waitSec; s >= 1; s--)
            {
                ct.ThrowIfCancellationRequested();
                onGlobalStatus($"后台等待云盘保存 ({s}s)...");
                foreach (var t in tasks) onTaskUpdate(t, $"等待云盘保存 ({s}s)...", 65, "");
                await Task.Delay(1000, ct).ConfigureAwait(false);
            }

            if (!await TryEnableChromiumUiaAsync(hwnd, ct).ConfigureAwait(false))
            {
                foreach (var t in tasks)
                {
                    onTaskUpdate(t, "已提交云下载", 85, "当前 PikPak 未开启无障碍识别，需要重启以自动点击下载到设备");
                }
                return (true, 0, true, "已在后台提交批量云下载，但当前 PikPak 未启用界面元素识别，需要重启后继续自动下载");
            }

            var folderDesc = !string.IsNullOrEmpty(cloudFolder) ? $"文件夹「{cloudFolder}」" : "最近保存";
            onGlobalStatus($"正在等待云盘保存完成并稳定 ({folderDesc})...");
            var cloudReadyInTargetFolder = await WaitForCloudSavesCompleteAsync(
                hwnd,
                tasks,
                beforeRecentNames,
                submitStartTime,
                cloudFolder,
                beforeSnapshotInTargetFolder,
                previousForeground,
                onGlobalStatus,
                onTaskUpdate,
                ct).ConfigureAwait(false);

            onGlobalStatus($"正在后台从{folderDesc}触发下载...");
            var triggeredItems = await LocateInMyPackAndDownloadAsync(
                hwnd,
                tasks,
                beforeRecentNames,
                submitStartTime,
                cloudFolder,
                previousForeground,
                onTaskUpdate,
                ct,
                beforeSnapshotInTargetFolder,
                skipInitialRefresh: cloudReadyInTargetFolder).ConfigureAwait(false);
            var deviceCount = triggeredItems.Count;
            if (cfg.PikPakCleanupCloudAfterDownload && deviceCount > 0)
            {
                var cleanup = await RunPostDownloadCloudCleanupAsync(hwnd, triggeredItems, submitStartTime, cloudFolder, previousForeground, onGlobalStatus, onTaskUpdate, ct).ConfigureAwait(false);
                return (true, deviceCount, false, $"已在后台提交 {tasks.Count} 项云下载并触发 {deviceCount} 项下载到设备；{cleanup.Summary}");
            }
            return deviceCount > 0
                ? (true, deviceCount, false, $"已在后台提交 {tasks.Count} 项云下载，并从{folderDesc}自动触发 {deviceCount} 项下载到设备")
                : (true, 0, false, $"已在后台提交 {tasks.Count} 项云下载，请稍后在{folderDesc}查看并下载");
        }
        catch (OperationCanceledException)
        {
            return (false, 0, false, "用户已停止操作");
        }
        catch (Exception ex)
        {
            LogDiag($"Exception: {ex}");
            return (false, 0, false, $"自动化执行异常：{ex.Message}");
        }
    }

    /// <summary>
    /// Restarts PikPak with --force-renderer-accessibility in the background and resumes locating & downloading the submitted anime items to device.
    /// </summary>
    public static async Task<(bool Ok, int DeviceTriggered, string Summary)> ContinueDeviceDownloadAfterRestartAsync(
        List<DownloadTaskItem> tasks,
        AppConfig cfg,
        Action<string> onGlobalStatus,
        Action<DownloadTaskItem, string, double, string> onTaskUpdate,
        CancellationToken ct,
        DateTime? submitStartTime = null)
    {
        if (tasks.Count == 0) return (false, 0, "没有待处理的任务");

        try
        {
            var effectiveStart = submitStartTime ?? DateTime.Now.AddMinutes(-2);
            var previousForeground = GetForegroundWindow();
            onGlobalStatus("正在以自动识别模式后台重启 PikPak...");
            var restartRes = RestartPikPakWithAccessibility(cfg.PikPakExePath);
            if (!restartRes.Ok)
            {
                return (false, 0, restartRes.Message);
            }

            IntPtr hwnd = IntPtr.Zero;
            for (var i = 0; i < 40; i++)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(500, ct).ConfigureAwait(false);
                var handles = FindPikPakWindowHandles();
                if (handles.Count > 0)
                {
                    _ = SetWindowPos(handles[0], HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    KeepPikPakInBackground(handles[0], previousForeground);
                    if (IsUiaTreeAccessible(handles[0]))
                    {
                        hwnd = handles[0];
                        break;
                    }
                }
            }

            if (hwnd == IntPtr.Zero)
            {
                var fallbackHandles = FindPikPakWindowHandles();
                if (fallbackHandles.Count > 0 && await TryEnableChromiumUiaAsync(fallbackHandles[0], ct).ConfigureAwait(false))
                {
                    hwnd = fallbackHandles[0];
                }
            }

            if (hwnd == IntPtr.Zero)
            {
                return (false, 0, "重启 PikPak 后仍未能读取界面元素，请手动在 PikPak 中点击下载");
            }

            EnsureWindowReadyInBackground(hwnd, previousForeground);
            await Task.Delay(1200, ct).ConfigureAwait(false);
            var cloudFolder = NormalizeCloudFolderName(cfg.PikPakCloudFolderName);
            var folderDesc = !string.IsNullOrEmpty(cloudFolder) ? $"文件夹「{cloudFolder}」" : "最近保存";
            onGlobalStatus($"正在后台从{folderDesc}触发下载...");

            var triggeredItems = await LocateInMyPackAndDownloadAsync(hwnd, tasks, null, effectiveStart, cloudFolder, previousForeground, onTaskUpdate, ct).ConfigureAwait(false);
            var deviceCount = triggeredItems.Count;
            if (cfg.PikPakCleanupCloudAfterDownload && deviceCount > 0)
            {
                var cleanup = await RunPostDownloadCloudCleanupAsync(hwnd, triggeredItems, effectiveStart, cloudFolder, previousForeground, onGlobalStatus, onTaskUpdate, ct).ConfigureAwait(false);
                return (true, deviceCount, $"已自动触发 {deviceCount} 项下载到设备；{cleanup.Summary}");
            }
            return deviceCount > 0
                ? (true, deviceCount, $"已在后台自动触发 {deviceCount} 项下载到设备")
                : (false, 0, $"未在{folderDesc}找到可下载项，可能离线任务仍在解析中，请稍后手动下载");
        }
        catch (OperationCanceledException)
        {
            return (false, 0, "用户已停止操作");
        }
        catch (Exception ex)
        {
            return (false, 0, $"自动继续下载异常：{ex.Message}");
        }
    }
}
