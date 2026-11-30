using System.Collections.Generic;
using System.Linq;

namespace MikanMagnetApp.Models;

public sealed class AppConfig
{
    public string BaseUrl { get; set; } = "https://mikanani.me";
    public string ProxyMode { get; set; } = "system"; // "system" | "custom" | "direct"
    public string ProxyUrl { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 15;
    public string Theme { get; set; } = "Light"; // "Dark" | "Light"
    public List<string> SearchHistory { get; set; } = new();
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool WindowMaximized { get; set; }
    public double? RightPanelRatio { get; set; }

    // Local PikPak Batch Cloud-Download & My Pack Auto-Device-Download
    public string PikPakExePath { get; set; } = "";
    public string PikPakCloudFolderName { get; set; } = "番剧下载";
    public bool PikPakAutoConfirm { get; set; } = true;
    public bool PikPakAutoDownloadToDevice { get; set; } = true;
    public bool PikPakCleanupCloudAfterDownload { get; set; } = false;
    public int PikPakConfirmDelayMs { get; set; } = 1500;
    public int PikPakCloudWaitSeconds { get; set; } = 6;
    public List<FavoriteBangumi> FavoriteBangumis { get; set; } = new();

    public AppConfig Clone() => new()
    {
        BaseUrl = BaseUrl,
        ProxyMode = ProxyMode,
        ProxyUrl = ProxyUrl,
        TimeoutSeconds = TimeoutSeconds,
        Theme = Theme,
        SearchHistory = new List<string>(SearchHistory),
        WindowWidth = WindowWidth,
        WindowHeight = WindowHeight,
        WindowLeft = WindowLeft,
        WindowTop = WindowTop,
        WindowMaximized = WindowMaximized,
        RightPanelRatio = RightPanelRatio,
        PikPakExePath = PikPakExePath,
        PikPakCloudFolderName = PikPakCloudFolderName,
        PikPakAutoConfirm = PikPakAutoConfirm,
        PikPakAutoDownloadToDevice = PikPakAutoDownloadToDevice,
        PikPakCleanupCloudAfterDownload = PikPakCleanupCloudAfterDownload,
        PikPakConfirmDelayMs = PikPakConfirmDelayMs,
        PikPakCloudWaitSeconds = PikPakCloudWaitSeconds,
        FavoriteBangumis = FavoriteBangumis.Select(f => f.Clone()).ToList()
    };
}
