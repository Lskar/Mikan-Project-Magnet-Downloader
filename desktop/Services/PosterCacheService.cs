using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MikanMagnetApp.Models;

namespace MikanMagnetApp.Services;

public sealed class PosterCacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _cacheRootDir;
    private readonly string _seasonsDir;
    private readonly string _coversDir;

    public sealed record CacheStats(int SeasonCount, int CoverCount, long TotalBytes);

    private sealed class CachedSeasonFile
    {
        public int Year { get; set; }
        public string Season { get; set; } = "";
        public DateTime CachedAtUtc { get; set; }
        public List<CachedBangumiCard> Cards { get; set; } = new();
    }

    private sealed class CachedBangumiCard
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string CoverPath { get; set; } = "";
        public string CoverUrl { get; set; } = "";
        public string PageUrl { get; set; } = "";
        public string UpdateText { get; set; } = "";
        public string SeasonLabel { get; set; } = "";
    }

    public PosterCacheService(string? cacheRootDirectory = null)
    {
        _cacheRootDir = string.IsNullOrWhiteSpace(cacheRootDirectory)
            ? Path.Combine(ConfigService.ResolveDataDirectory(), "cache")
            : cacheRootDirectory;
        _seasonsDir = Path.Combine(_cacheRootDir, "seasons");
        _coversDir = Path.Combine(_cacheRootDir, "covers");
    }

    public string CacheRootDirectory => _cacheRootDir;

    public static string BuildCoverCacheKey(string? coverUrl)
    {
        if (string.IsNullOrWhiteSpace(coverUrl)) return "";
        var trimmed = coverUrl.Trim();
        string normalized;
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            normalized = uri.AbsolutePath.StartsWith("/images/", StringComparison.OrdinalIgnoreCase)
                ? uri.PathAndQuery.Trim().ToLowerInvariant()
                : uri.AbsoluteUri.Trim().ToLowerInvariant();
        }
        else
        {
            normalized = trimmed.ToLowerInvariant();
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash).ToLowerInvariant()[..32];
    }

    private static string MapSeasonToken(string? season) => season?.Trim() switch
    {
        "冬" => "winter",
        "春" => "spring",
        "夏" => "summer",
        "秋" => "autumn",
        _ => "unknown"
    };

    private string GetSeasonFilePath(int year, string season) =>
        Path.Combine(_seasonsDir, $"{year}-{MapSeasonToken(season)}.json");

    private string GetCoverFilePath(string coverUrl)
    {
        var key = BuildCoverCacheKey(coverUrl);
        return string.IsNullOrEmpty(key) ? "" : Path.Combine(_coversDir, $"{key}.img");
    }

    public bool TryLoadSeason(int year, string season, string currentBaseUrl, out List<BangumiCard> cards)
    {
        cards = new List<BangumiCard>();
        try
        {
            var path = GetSeasonFilePath(year, season);
            if (!File.Exists(path)) return false;

            var json = File.ReadAllText(path, Encoding.UTF8);
            var dto = JsonSerializer.Deserialize<CachedSeasonFile>(json, JsonOptions);
            if (dto?.Cards == null || dto.Cards.Count == 0) return false;

            var cleanBase = (currentBaseUrl ?? "").TrimEnd('/');
            foreach (var c in dto.Cards)
            {
                if (string.IsNullOrWhiteSpace(c.Id) || string.IsNullOrWhiteSpace(c.Title)) continue;
                var coverUrl = !string.IsNullOrWhiteSpace(c.CoverPath)
                    ? MikanParser.NormalizeCoverUrl(c.CoverPath, cleanBase)
                    : (c.CoverUrl ?? "");
                var pageUrl = !string.IsNullOrWhiteSpace(cleanBase)
                    ? $"{cleanBase}/Home/Bangumi/{c.Id}"
                    : (c.PageUrl ?? "");
                cards.Add(new BangumiCard
                {
                    Id = c.Id,
                    Title = c.Title,
                    CoverPath = c.CoverPath ?? "",
                    CoverUrl = coverUrl,
                    PageUrl = pageUrl,
                    UpdateText = c.UpdateText ?? "",
                    SeasonLabel = string.IsNullOrWhiteSpace(c.SeasonLabel) ? $"{year} {season}" : c.SeasonLabel,
                    IsCoverLoading = !string.IsNullOrWhiteSpace(coverUrl)
                });
            }

            return cards.Count > 0;
        }
        catch
        {
            cards = new List<BangumiCard>();
            return false;
        }
    }

    public void SaveSeason(int year, string season, IEnumerable<BangumiCard> cards)
    {
        var list = cards?.ToList();
        if (list == null || list.Count == 0) return;

        var path = GetSeasonFilePath(year, season);
        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(_seasonsDir);
            var dto = new CachedSeasonFile
            {
                Year = year,
                Season = season ?? "",
                CachedAtUtc = DateTime.UtcNow,
                Cards = list.Select(c => new CachedBangumiCard
                {
                    Id = c.Id,
                    Title = c.Title,
                    CoverPath = c.CoverPath,
                    CoverUrl = c.CoverUrl,
                    PageUrl = c.PageUrl,
                    UpdateText = c.UpdateText,
                    SeasonLabel = c.SeasonLabel
                }).ToList()
            };

            var json = JsonSerializer.Serialize(dto, JsonOptions);
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignore */ }
        }
    }

    public bool TryReadCoverBytes(string? coverUrl, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        try
        {
            var path = GetCoverFilePath(coverUrl ?? "");
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;

            var info = new FileInfo(path);
            if (info.Length < 16) return false;

            bytes = File.ReadAllBytes(path);
            return bytes.Length >= 16;
        }
        catch
        {
            bytes = Array.Empty<byte>();
            return false;
        }
    }

    public void SaveCoverBytes(string? coverUrl, byte[] bytes)
    {
        if (bytes == null || bytes.Length < 16) return;
        var path = GetCoverFilePath(coverUrl ?? "");
        if (string.IsNullOrEmpty(path)) return;

        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(_coversDir);
            File.WriteAllBytes(tmp, bytes);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignore */ }
        }
    }

    public CacheStats GetStats()
    {
        var seasonCount = 0;
        var coverCount = 0;
        long totalBytes = 0;

        try
        {
            if (Directory.Exists(_seasonsDir))
            {
                foreach (var fi in new DirectoryInfo(_seasonsDir).EnumerateFiles("*.json"))
                {
                    seasonCount++;
                    totalBytes += fi.Length;
                }
            }

            if (Directory.Exists(_coversDir))
            {
                foreach (var fi in new DirectoryInfo(_coversDir).EnumerateFiles("*.img"))
                {
                    coverCount++;
                    totalBytes += fi.Length;
                }
            }
        }
        catch
        {
            // Ignore transient IO stats errors
        }

        return new CacheStats(seasonCount, coverCount, totalBytes);
    }

    public void ClearAll()
    {
        foreach (var dir in new[] { _seasonsDir, _coversDir })
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir))
                {
                    try { File.Delete(f); } catch { /* ignore single locked file */ }
                }
            }
            catch
            {
                // Ignore directory cleanup errors
            }
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{Math.Max(0, bytes)} B";
        double val = bytes / 1024.0;
        if (val < 1024) return $"{val:F1} KB";
        val /= 1024.0;
        if (val < 1024) return $"{val:F1} MB";
        val /= 1024.0;
        return $"{val:F2} GB";
    }
}
