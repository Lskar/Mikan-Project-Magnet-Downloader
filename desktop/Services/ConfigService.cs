using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MikanMagnetApp.Models;

namespace MikanMagnetApp.Services;

public sealed class ConfigService
{
    private const long MaxBackupFileBytes = 20L * 1024 * 1024;
    private const int MaxSearchHistoryItems = 30;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly JsonSerializerOptions BackupJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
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

        return SanitizeConfig(cfg, strictUrls: false);
    }

    private static AppConfig SanitizeConfig(AppConfig incoming, bool strictUrls)
    {
        var baseUrl = strictUrls
            ? NormalizeBaseUrl(incoming.BaseUrl)
            : SafeNormalizeBaseUrl(incoming.BaseUrl);
        var proxyUrl = strictUrls
            ? NormalizeProxyUrl(incoming.ProxyUrl)
            : SafeNormalizeProxyUrl(incoming.ProxyUrl);

        var next = new AppConfig
        {
            BaseUrl = baseUrl,
            ProxyMode = incoming.ProxyMode is "system" or "custom" or "direct" ? incoming.ProxyMode : "system",
            ProxyUrl = proxyUrl,
            TimeoutSeconds = incoming.TimeoutSeconds is >= 3 and <= 120 ? incoming.TimeoutSeconds : 15,
            Theme = incoming.Theme == "Dark" ? "Dark" : "Light",
            SearchHistory = SanitizeSearchHistory(incoming.SearchHistory),
            WindowWidth = incoming.WindowWidth,
            WindowHeight = incoming.WindowHeight,
            WindowLeft = incoming.WindowLeft,
            WindowTop = incoming.WindowTop,
            WindowMaximized = incoming.WindowMaximized,
            RightPanelRatio = incoming.RightPanelRatio,
            PikPakExePath = (incoming.PikPakExePath ?? "").Trim(),
            PikPakCloudFolderName = incoming.PikPakCloudFolderName == null
                ? "番剧下载"
                : PikPakService.NormalizeCloudFolderName(incoming.PikPakCloudFolderName),
            PikPakAutoConfirm = incoming.PikPakAutoConfirm,
            PikPakAutoDownloadToDevice = incoming.PikPakAutoDownloadToDevice,
            PikPakCleanupCloudAfterDownload = incoming.PikPakCleanupCloudAfterDownload,
            PikPakConfirmDelayMs = incoming.PikPakConfirmDelayMs is >= 500 and <= 10000 ? incoming.PikPakConfirmDelayMs : 1500,
            PikPakCloudWaitSeconds = incoming.PikPakCloudWaitSeconds is >= 2 and <= 60 ? incoming.PikPakCloudWaitSeconds : 6,
            FavoriteBangumis = SanitizeFavorites(incoming.FavoriteBangumis)
        };
        SanitizeLayout(next);
        return next;
    }

    private static string SafeNormalizeBaseUrl(string? raw)
    {
        try { return NormalizeBaseUrl(raw); }
        catch { return "https://mikanani.me"; }
    }

    private static string SafeNormalizeProxyUrl(string? raw)
    {
        try { return NormalizeProxyUrl(raw); }
        catch { return ""; }
    }

    private static List<string> SanitizeSearchHistory(List<string>? raw)
    {
        var result = new List<string>();
        if (raw == null) return result;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in raw)
        {
            var term = (item ?? "").Trim();
            if (string.IsNullOrEmpty(term)) continue;
            if (!seen.Add(term)) continue;
            result.Add(term);
            if (result.Count >= MaxSearchHistoryItems) break;
        }
        return result;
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
        var next = SanitizeConfig(incoming, strictUrls: true);

        var dir = Path.GetDirectoryName(_configPath);
        var json = JsonSerializer.Serialize(next, JsonOptions);
        WriteTextAtomic(_configPath, json);
        return next;
    }

    private static void WriteTextAtomic(string targetPath, string content)
    {
        var dir = Path.GetDirectoryName(targetPath);
        lock (FileLock)
        {
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tmpPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tmpPath, content, new UTF8Encoding(false));
                File.Move(tmpPath, targetPath, overwrite: true);
            }
            catch
            {
                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { /* ignore cleanup */ }
                throw;
            }
        }
    }

    public AppBackupPackage CreateBackupPackage(AppConfig current, string? appVersion = null)
    {
        var sanitized = SanitizeConfig(current ?? new AppConfig(), strictUrls: false);
        return new AppBackupPackage
        {
            Format = AppBackupPackage.FormatId,
            SchemaVersion = AppBackupPackage.CurrentSchemaVersion,
            AppVersion = string.IsNullOrWhiteSpace(appVersion) ? "2.1.0" : appVersion.Trim(),
            ExportedAtUtc = DateTime.UtcNow,
            Data = sanitized
        };
    }

    public AppBackupPackage ExportBackup(string filePath, AppConfig current, string? appVersion = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("备份文件保存路径不能为空");
        }

        var fullPath = Path.GetFullPath(filePath.Trim());
        var package = CreateBackupPackage(current, appVersion);
        var json = JsonSerializer.Serialize(package, BackupJsonOptions);
        WriteTextAtomic(fullPath, json);
        return package;
    }

    public static AppBackupPackage ReadBackupFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            throw new ArgumentException("未找到所选备份文件");
        }

        var info = new FileInfo(filePath);
        if (info.Length <= 0)
        {
            throw new ArgumentException("所选备份文件为空，无法恢复");
        }
        if (info.Length > MaxBackupFileBytes)
        {
            throw new ArgumentException("备份文件过大（超过 20 MB），请确认文件是否正确");
        }

        var raw = File.ReadAllText(filePath, Encoding.UTF8);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new ArgumentException("所选备份文件内容为空，无法恢复");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(raw);
        }
        catch (JsonException)
        {
            throw new ArgumentException("所选文件不是有效的 JSON 格式，无法恢复");
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("所选文件格式不正确（根节点必须是 JSON 对象）");
            }

            static bool TryGetPropIgnoreCase(JsonElement obj, string name, out JsonElement val)
            {
                foreach (var prop in obj.EnumerateObject())
                {
                    if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        val = prop.Value;
                        return true;
                    }
                }
                val = default;
                return false;
            }

            AppBackupPackage? package = null;

            // Case A: Standard AppBackupPackage container
            if (TryGetPropIgnoreCase(doc.RootElement, "Data", out var dataProp) &&
                dataProp.ValueKind == JsonValueKind.Object)
            {
                var hasFormat = TryGetPropIgnoreCase(doc.RootElement, "Format", out var fmtProp) &&
                                fmtProp.ValueKind == JsonValueKind.String &&
                                string.Equals(fmtProp.GetString(), AppBackupPackage.FormatId, StringComparison.OrdinalIgnoreCase);
                var hasSchema = TryGetPropIgnoreCase(doc.RootElement, "SchemaVersion", out _);

                if (hasFormat || hasSchema)
                {
                    package = JsonSerializer.Deserialize<AppBackupPackage>(raw, BackupJsonOptions);
                    if (package?.Data == null)
                    {
                        throw new ArgumentException("备份文件缺少有效的 Data 数据段");
                    }
                }
            }

            // Case B: Raw config.json fallback compatibility
            if (package == null)
            {
                string[] knownConfigKeys =
                {
                    "BaseUrl", "FavoriteBangumis", "SearchHistory",
                    "PikPakCloudFolderName", "ProxyMode", "Theme", "PikPakExePath"
                };

                var looksLikeRawConfig = knownConfigKeys.Any(k => TryGetPropIgnoreCase(doc.RootElement, k, out _));
                if (!looksLikeRawConfig)
                {
                    throw new ArgumentException("所选文件不是有效的蜜柑磁链助手备份文件或配置文件");
                }

                var rawCfg = JsonSerializer.Deserialize<AppConfig>(raw, BackupJsonOptions)
                    ?? throw new ArgumentException("配置文件解析失败");

                package = new AppBackupPackage
                {
                    Format = "RawConfig",
                    SchemaVersion = 0,
                    AppVersion = "",
                    ExportedAtUtc = info.LastWriteTimeUtc,
                    Data = rawCfg
                };
            }

            package.Data = SanitizeConfig(package.Data, strictUrls: false);
            return package;
        }
    }

    public (AppConfig RestoredConfig, int AppliedFavorites, int AppliedHistory, bool PikPakPathAutoAdjusted, string SafetyBackupPath) RestoreFromBackup(
        AppBackupPackage package,
        AppConfig current,
        bool mergeOnly,
        Func<string>? detectPikPakExe = null,
        Func<string, bool>? fileExists = null)
    {
        if (package?.Data == null)
        {
            throw new ArgumentException("备份数据无效");
        }

        var safeCurrent = current ?? new AppConfig();
        var safetyBackupPath = "";
        try
        {
            var dir = Path.GetDirectoryName(_configPath);
            if (!string.IsNullOrEmpty(dir))
            {
                var prePath = Path.Combine(dir, "config.pre-restore.bak.json");
                ExportBackup(prePath, safeCurrent);
                safetyBackupPath = prePath;
            }
        }
        catch
        {
            safetyBackupPath = "";
        }

        if (mergeOnly)
        {
            var next = safeCurrent.Clone();
            var existingFavIds = new HashSet<string>(next.FavoriteBangumis.Select(f => f.Id), StringComparer.Ordinal);
            var addedFavs = 0;
            foreach (var fav in package.Data.FavoriteBangumis)
            {
                if (fav == null || string.IsNullOrWhiteSpace(fav.Id)) continue;
                var id = fav.Id.Trim();
                if (!existingFavIds.Add(id)) continue;
                next.FavoriteBangumis.Add(fav.Clone());
                addedFavs++;
            }

            var existingHistory = new HashSet<string>(next.SearchHistory, StringComparer.OrdinalIgnoreCase);
            var addedHistory = 0;
            foreach (var term in package.Data.SearchHistory)
            {
                var trimmed = (term ?? "").Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;
                if (next.SearchHistory.Count >= MaxSearchHistoryItems) break;
                if (!existingHistory.Add(trimmed)) continue;
                next.SearchHistory.Add(trimmed);
                addedHistory++;
            }

            var savedMerged = Save(next);
            return (savedMerged, addedFavs, addedHistory, false, safetyBackupPath);
        }

        var restored = package.Data.Clone();
        // Preserve current machine's live window coordinates/size so cross-monitor restore never goes off-screen
        restored.WindowWidth = safeCurrent.WindowWidth;
        restored.WindowHeight = safeCurrent.WindowHeight;
        restored.WindowLeft = safeCurrent.WindowLeft;
        restored.WindowTop = safeCurrent.WindowTop;
        restored.WindowMaximized = safeCurrent.WindowMaximized;

        var existsCheck = fileExists ?? File.Exists;
        var detectExe = detectPikPakExe ?? PikPakService.DetectLocalPikPakExe;
        var pikPakPathAutoAdjusted = false;
        if (!string.IsNullOrWhiteSpace(restored.PikPakExePath) && !existsCheck(restored.PikPakExePath))
        {
            restored.PikPakExePath = (detectExe() ?? "").Trim();
            pikPakPathAutoAdjusted = true;
        }

        var savedFull = Save(restored);
        return (savedFull, savedFull.FavoriteBangumis.Count, savedFull.SearchHistory.Count, pikPakPathAutoAdjusted, safetyBackupPath);
    }
}
