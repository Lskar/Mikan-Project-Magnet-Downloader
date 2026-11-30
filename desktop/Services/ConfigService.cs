using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using MikanMagnetApp.Models;

namespace MikanMagnetApp.Services;

public sealed class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static readonly (string Label, string Url)[] PresetMirrors =
    {
        ("主站 mikanani.me", "https://mikanani.me"),
        ("镜像 mikanime.tv", "https://mikanime.tv")
    };

    private readonly string _configPath;

    public static string ResolveDataDirectory(string? baseDirectory = null)
    {
        var rawDir = string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory;
        var dir = Path.GetFullPath(rawDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fallbackDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MikanMagnetStudio");

        static bool IsUnderFolder(string candidate, string root)
        {
            if (string.IsNullOrWhiteSpace(root)) return false;
            var normRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(candidate, normRoot, StringComparison.OrdinalIgnoreCase) ||
                   candidate.StartsWith(normRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        var progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (IsUnderFolder(dir, progFiles) || IsUnderFolder(dir, progFilesX86))
        {
            Directory.CreateDirectory(fallbackDir);
            return fallbackDir;
        }

        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, $".write-test-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return dir;
        }
        catch
        {
            Directory.CreateDirectory(fallbackDir);
            return fallbackDir;
        }
    }

    public ConfigService(string? configPath = null)
    {
        _configPath = string.IsNullOrWhiteSpace(configPath)
            ? Path.Combine(ResolveDataDirectory(), "config.json")
            : configPath;
    }

    public string ConfigPath => _configPath;

    public static string NormalizeBaseUrl(string? rawUrl)
    {
        var trimmed = (rawUrl ?? "").Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ArgumentException("站点地址不能为空");
        }

        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = $"https://{trimmed}";
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException($"无效的站点地址: {rawUrl}");
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        return $"{uri.Scheme}://{uri.Authority}{path}";
    }

    public static string NormalizeProxyUrl(string? rawProxy)
    {
        var trimmed = (rawProxy ?? "").Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return "";
        }

        if (!trimmed.Contains("://", StringComparison.Ordinal))
        {
            trimmed = $"http://{trimmed}";
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttp)
        {
            throw new ArgumentException($"代理地址无效，请使用 http:// 格式（例如 http://127.0.0.1:7890）");
        }

        return uri.ToString().TrimEnd('/');
    }

    public AppConfig Load()
    {
        var cfg = new AppConfig();
        try
        {
            if (File.Exists(_configPath))
            {
                var raw = File.ReadAllText(_configPath, Encoding.UTF8);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    var loaded = JsonSerializer.Deserialize<AppConfig>(raw, JsonOptions);
                    if (loaded != null)
                    {
                        cfg = loaded;
                    }
                }
            }
        }
        catch
        {
            cfg = new AppConfig();
        }

        try { cfg.BaseUrl = NormalizeBaseUrl(cfg.BaseUrl); }
        catch { cfg.BaseUrl = "https://mikanani.me"; }

        try { cfg.ProxyUrl = NormalizeProxyUrl(cfg.ProxyUrl); }
        catch { cfg.ProxyUrl = ""; }

        if (cfg.ProxyMode != "system" && cfg.ProxyMode != "custom" && cfg.ProxyMode != "direct")
        {
            cfg.ProxyMode = "system";
        }

        if (cfg.TimeoutSeconds < 3 || cfg.TimeoutSeconds > 120)
        {
            cfg.TimeoutSeconds = 15;
        }

        if (cfg.Theme != "Dark" && cfg.Theme != "Light")
        {
            cfg.Theme = "Light";
        }

        cfg.SearchHistory ??= new List<string>();
        cfg.FavoriteBangumis = SanitizeFavorites(cfg.FavoriteBangumis);
        cfg.PikPakCloudFolderName = cfg.PikPakCloudFolderName == null
            ? "番剧下载"
            : PikPakService.NormalizeCloudFolderName(cfg.PikPakCloudFolderName);
        SanitizeLayout(cfg);
        return cfg;
    }

    private static List<FavoriteBangumi> SanitizeFavorites(List<FavoriteBangumi>? raw)
    {
        var result = new List<FavoriteBangumi>();
        if (raw == null) return result;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in raw)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Id)) continue;
            var id = item.Id.Trim();
            if (!seen.Add(id)) continue;
            result.Add(new FavoriteBangumi
            {
                Id = id,
                Title = string.IsNullOrWhiteSpace(item.Title) ? $"番剧 #{id}" : item.Title.Trim(),
                CoverPath = (item.CoverPath ?? "").Trim(),
                CoverUrl = (item.CoverUrl ?? "").Trim(),
                PageUrl = (item.PageUrl ?? "").Trim(),
                UpdateText = (item.UpdateText ?? "").Trim(),
                SeasonLabel = (item.SeasonLabel ?? "").Trim(),
                WatchStatus = BangumiCard.NormalizeWatchStatus(item.WatchStatus),
                AddedAtUtc = item.AddedAtUtc == default ? DateTime.UtcNow : item.AddedAtUtc
            });
        }
        return result;
    }

    private static double? SanitizePositive(double? val, double min, double max)
    {
        if (!val.HasValue || double.IsNaN(val.Value) || double.IsInfinity(val.Value)) return null;
        return Math.Clamp(val.Value, min, max);
    }

    private static double? SanitizeCoordinate(double? val)
    {
        if (!val.HasValue || double.IsNaN(val.Value) || double.IsInfinity(val.Value)) return null;
        return Math.Clamp(val.Value, -32000, 32000);
    }

    private static void SanitizeLayout(AppConfig cfg)
    {
        cfg.WindowWidth = SanitizePositive(cfg.WindowWidth, 640, 10000);
        cfg.WindowHeight = SanitizePositive(cfg.WindowHeight, 440, 10000);
        cfg.WindowLeft = SanitizeCoordinate(cfg.WindowLeft);
        cfg.WindowTop = SanitizeCoordinate(cfg.WindowTop);
        cfg.RightPanelRatio = SanitizePositive(cfg.RightPanelRatio, 0.18, 0.65);

        cfg.PikPakExePath = (cfg.PikPakExePath ?? "").Trim();
        cfg.PikPakCloudFolderName = PikPakService.NormalizeCloudFolderName(cfg.PikPakCloudFolderName);
        if (cfg.PikPakConfirmDelayMs < 500 || cfg.PikPakConfirmDelayMs > 10000)
        {
            cfg.PikPakConfirmDelayMs = 1500;
        }
        if (cfg.PikPakCloudWaitSeconds < 2 || cfg.PikPakCloudWaitSeconds > 60)
        {
            cfg.PikPakCloudWaitSeconds = 6;
        }
    }

    private static readonly object FileLock = new();

    public AppConfig Save(AppConfig incoming)
    {
        var next = new AppConfig
        {
            BaseUrl = NormalizeBaseUrl(incoming.BaseUrl),
            ProxyMode = incoming.ProxyMode is "system" or "custom" or "direct" ? incoming.ProxyMode : "system",
            ProxyUrl = NormalizeProxyUrl(incoming.ProxyUrl),
            TimeoutSeconds = incoming.TimeoutSeconds is >= 3 and <= 120 ? incoming.TimeoutSeconds : 15,
            Theme = incoming.Theme == "Dark" ? "Dark" : "Light",
            SearchHistory = incoming.SearchHistory != null ? new List<string>(incoming.SearchHistory) : new List<string>(),
            WindowWidth = incoming.WindowWidth,
            WindowHeight = incoming.WindowHeight,
            WindowLeft = incoming.WindowLeft,
            WindowTop = incoming.WindowTop,
            WindowMaximized = incoming.WindowMaximized,
            RightPanelRatio = incoming.RightPanelRatio,
            PikPakExePath = (incoming.PikPakExePath ?? "").Trim(),
            PikPakCloudFolderName = PikPakService.NormalizeCloudFolderName(incoming.PikPakCloudFolderName),
            PikPakAutoConfirm = incoming.PikPakAutoConfirm,
            PikPakAutoDownloadToDevice = incoming.PikPakAutoDownloadToDevice,
            PikPakCleanupCloudAfterDownload = incoming.PikPakCleanupCloudAfterDownload,
            PikPakConfirmDelayMs = incoming.PikPakConfirmDelayMs is >= 500 and <= 10000 ? incoming.PikPakConfirmDelayMs : 1500,
            PikPakCloudWaitSeconds = incoming.PikPakCloudWaitSeconds is >= 2 and <= 60 ? incoming.PikPakCloudWaitSeconds : 6,
            FavoriteBangumis = SanitizeFavorites(incoming.FavoriteBangumis)
        };
        SanitizeLayout(next);

        var dir = Path.GetDirectoryName(_configPath);
        var json = JsonSerializer.Serialize(next, JsonOptions);

        lock (FileLock)
        {
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tmpPath = $"{_configPath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tmpPath, json, new UTF8Encoding(false));
                File.Move(tmpPath, _configPath, overwrite: true);
            }
            catch
            {
                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { /* ignore cleanup */ }
                throw;
            }
        }
        return next;
    }
}
