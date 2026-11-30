using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using MikanMagnetApp.Models;

namespace MikanMagnetApp.Services;

public static class TorrentMetadataParser
{
    public static readonly string[] PublicTrackers =
    {
        "udp://tracker.opentrackr.org:1337/announce",
        "udp://open.stealth.si:80/announce",
        "udp://tracker.torrent.eu.org:451/announce",
        "udp://exodus.desync.com:6969/announce",
        "udp://tracker.moeking.me:6969/announce",
        "https://tr.nyacat.pw:443/announce"
    };

    private static readonly Regex SeasonalTagRe = new(
        @"^(?:\u2605.*\u2605|\d{1,2}月新番|新番|合集|完结|连载|招募|招新|急招|v\d+|rev\d*)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex TechTagExcludeRe = new(
        @"^(?:1080p|720p|2160p|4k|mkv|mp4|hevc|avc|chs|cht|gb|big5|webrip|web-dl|bdrip|10bit|8bit)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SizeRe = new(
        @"^(\d+(?:\.\d+)?)\s*(B|KB|MB|GB|TB|KiB|MiB|GiB|TiB)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SizeStripRe = new(
        @"\d+(?:\.\d+)?\s*(?:GB|MB|KB|TB|GiB|MiB|KiB)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static long ParseSizeToBytes(string? sizeStr)
    {
        if (string.IsNullOrWhiteSpace(sizeStr)) return 0;
        var m = SizeRe.Match(sizeStr.Trim());
        if (!m.Success) return 0;
        if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
        {
            return 0;
        }
        var unit = m.Groups[2].Value.ToUpperInvariant();
        double mult = unit switch
        {
            "B" => 1,
            "KB" or "KIB" => 1024.0,
            "MB" or "MIB" => 1024.0 * 1024,
            "GB" or "GIB" => 1024.0 * 1024 * 1024,
            "TB" or "TIB" => 1024.0 * 1024 * 1024 * 1024,
            _ => 1
        };
        return (long)Math.Round(val * mult);
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "";
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        var idx = 0;
        double val = bytes;
        while (val >= 1024 && idx < units.Length - 1)
        {
            val /= 1024;
            idx++;
        }
        if (idx == 0) return $"{Math.Round(val)} B";
        var formatted = val >= 100
            ? val.ToString("0.#", CultureInfo.InvariantCulture)
            : val.ToString("0.##", CultureInfo.InvariantCulture);
        return $"{formatted} {units[idx]}";
    }

    public static string ExtractInfoHash(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var str = input.Trim();

        var m1 = Regex.Match(str, @"xt=urn:btih:([a-fA-F0-9]{40})", RegexOptions.IgnoreCase);
        if (m1.Success) return m1.Groups[1].Value.ToLowerInvariant();

        var m2 = Regex.Match(str, @"xt=urn:btih:([a-zA-Z2-7]{32})", RegexOptions.IgnoreCase);
        if (m2.Success) return m2.Groups[1].Value.ToLowerInvariant();

        var m3 = Regex.Match(str, @"/Home/Episode/([a-fA-F0-9]{40})", RegexOptions.IgnoreCase);
        if (m3.Success) return m3.Groups[1].Value.ToLowerInvariant();

        var m4 = Regex.Match(str, @"/([a-fA-F0-9]{40})\.torrent(?:\?|$)", RegexOptions.IgnoreCase);
        if (m4.Success) return m4.Groups[1].Value.ToLowerInvariant();

        if (Regex.IsMatch(str, @"^[a-fA-F0-9]{40}$")) return str.ToLowerInvariant();

        return "";
    }

    public static string BuildMagnetLink(
        string? magnet,
        string? infoHash,
        string? title,
        bool compact = false,
        bool includeTrackers = false)
    {
        var hash = ExtractInfoHash(magnet);
        if (string.IsNullOrEmpty(hash)) hash = ExtractInfoHash(infoHash);
        if (string.IsNullOrEmpty(hash)) return magnet ?? "";

        var result = $"magnet:?xt=urn:btih:{hash}";
        if (compact && !includeTrackers)
        {
            return result;
        }

        if (!compact && !string.IsNullOrWhiteSpace(title))
        {
            result += $"&dn={Uri.EscapeDataString(title.Trim())}";
        }

        if (includeTrackers)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!compact && !string.IsNullOrEmpty(magnet))
            {
                foreach (Match trMatch in Regex.Matches(magnet, @"[?&]tr=([^&]+)", RegexOptions.IgnoreCase))
                {
                    try
                    {
                        var decoded = Uri.UnescapeDataString(trMatch.Groups[1].Value);
                        if (!string.IsNullOrWhiteSpace(decoded) && seen.Add(decoded))
                        {
                            result += $"&tr={Uri.EscapeDataString(decoded)}";
                        }
                    }
                    catch { /* ignore malformed */ }
                }
            }

            foreach (var tr in PublicTrackers)
            {
                if (seen.Add(tr))
                {
                    result += $"&tr={Uri.EscapeDataString(tr)}";
                }
            }
        }

        return result;
    }

    private static string ExtractSubgroupFromTitle(string title)
    {
        foreach (Match m in Regex.Matches(title, @"[\[【]([^\]】]{1,40})[\]】]"))
        {
            var candidate = m.Groups[1].Value.Trim();
            if (string.IsNullOrEmpty(candidate)) continue;
            if (SeasonalTagRe.IsMatch(candidate)) continue;
            if (TechTagExcludeRe.IsMatch(candidate)) continue;
            return candidate;
        }

        // Support star-delimited prefixes like "六四位元字幕组[星号]番剧名..."
        var starMatch = Regex.Match(title, @"^\s*([^\u2605\[\]【】\r\n]{2,24}?)\u2605");
        if (starMatch.Success)
        {
            var candidate = starMatch.Groups[1].Value.Trim();
            if (!string.IsNullOrEmpty(candidate) && !SeasonalTagRe.IsMatch(candidate))
            {
                return candidate;
            }
        }

        return "未知字幕组";
    }

    private static string ParseResolution(string title)
    {
        if (Regex.IsMatch(title, @"(?:2160p|4k|3840\s*[x×]\s*2160|uhd)", RegexOptions.IgnoreCase)) return "2160p";
        if (Regex.IsMatch(title, @"(?:1080[pi]|1920\s*[x×]\s*1080|\bfhd\b)", RegexOptions.IgnoreCase)) return "1080p";
        if (Regex.IsMatch(title, @"(?:720p|1280\s*[x×]\s*720)", RegexOptions.IgnoreCase)) return "720p";
        if (Regex.IsMatch(title, @"(?:480p|576p|848\s*[x×]\s*480)", RegexOptions.IgnoreCase)) return "480p";
        return "未知";
    }

    private static (string Format, bool Inferred) ParseFormat(string title)
    {
        if (Regex.IsMatch(title, @"\.mkv\b|(?:^|[\[\(【_\s\-&\u2605])mkv(?:[\]\)】_\s\-&\u2605]|$)", RegexOptions.IgnoreCase))
            return ("MKV", false);
        if (Regex.IsMatch(title, @"\.mp4\b|(?:^|[\[\(【_\s\-&\u2605])mp4(?:[\]\)】_\s\-&\u2605]|$)", RegexOptions.IgnoreCase))
            return ("MP4", false);
        if (Regex.IsMatch(title, @"(?:内封|內封|外挂|外掛|softsub|\.ass\b)", RegexOptions.IgnoreCase))
            return ("MKV", true);
        return ("未知", false);
    }

    private static string ParseSubtitleLang(string title)
    {
        var sanitized = SizeStripRe.Replace(title, " ");

        // Check explicit no-subtitle markers FIRST so "无中字"/"无字幕" is never misread as "简中"
        if (Regex.IsMatch(sanitized, @"(?:无中字|無中字|无中文|無中文|无字幕|無字幕|无字|無字|生肉|不带字幕|不含字幕|纯生肉|no[\s_-]?sub)", RegexOptions.IgnoreCase))
        {
            return "无字/生肉";
        }

        if (Regex.IsMatch(
            sanitized,
            @"(?:简繁|繁简|简日繁|简繁日|CHS[\s&_+\-/]*CHT|CHT[\s&_+\-/]*CHS|GB[\s&_+\-/]*BIG5|BIG5[\s&_+\-/]*GB|JPSC[\s&_+\-/]*JPTC|JPTC[\s&_+\-/]*JPSC|(?:^|[\[\(【_\s\-&+])(?:SC[\s&_+\-/]+TC|TC[\s&_+\-/]+SC|SC_TC|TC_SC|SCT|CHS_CHT)(?:[\]\)】_\s\-&+]|$))",
            RegexOptions.IgnoreCase))
        {
            return "简繁";
        }

        var hasSimp =
            Regex.IsMatch(sanitized, @"(?:简中|简体|简日|简内封|简内嵌|简外挂|zh[-_]?hans|zh[-_]?cn)", RegexOptions.IgnoreCase) ||
            Regex.IsMatch(sanitized, @"(?:^|[\[\(【_\s\-&+])(?:CHS|JPSC|CHS_JP|JP_CHS|SC|GB)(?:[\]\)】_\s\-&+]|$)", RegexOptions.IgnoreCase);

        var hasTrad =
            Regex.IsMatch(sanitized, @"(?:繁中|繁体|繁體|繁日|繁内封|繁内嵌|繁外挂|zh[-_]?hant|zh[-_]?tw|zh[-_]?hk)", RegexOptions.IgnoreCase) ||
            Regex.IsMatch(sanitized, @"(?:^|[\[\(【_\s\-&+])(?:CHT|JPTC|CHT_JP|JP_CHT|TC|BIG5)(?:[\]\)】_\s\-&+]|$)", RegexOptions.IgnoreCase);

        if (hasSimp && hasTrad) return "简繁";
        if (hasSimp) return "简中";
        if (hasTrad) return "繁中";

        if (Regex.IsMatch(sanitized, @"(?:中字|中文字幕|中日|双语|雙語)")) return "简中";
        if (Regex.IsMatch(sanitized, @"(?:^|[\[\(【_\s\-&+])(?:RAW|RAWS|JP_ONLY)(?:[\]\)】_\s\-&+]|$)", RegexOptions.IgnoreCase))
        {
            return "无字/生肉";
        }

        return "未知";
    }

    private static string ParseSubtitleType(string title)
    {
        if (Regex.IsMatch(title, @"(?:内封|內封|封字幕|softsub)", RegexOptions.IgnoreCase)) return "内封";
        if (Regex.IsMatch(title, @"(?:内嵌|內嵌|硬字|hardsub)", RegexOptions.IgnoreCase)) return "内嵌";
        if (Regex.IsMatch(title, @"(?:外挂|外掛|extsub)", RegexOptions.IgnoreCase)) return "外挂";
        return "未知";
    }

    private static string ParseCodec(string title)
    {
        if (Regex.IsMatch(title, @"(?:hevc|x265|h\.?265|ma10p)", RegexOptions.IgnoreCase)) return "HEVC";
        if (Regex.IsMatch(title, @"(?:^|[\[\(【_\s\-&])av1(?:[\]\)】_\s\-&]|$)", RegexOptions.IgnoreCase)) return "AV1";
        if (Regex.IsMatch(title, @"(?:avc|x264|h\.?264|hi10p)", RegexOptions.IgnoreCase)) return "AVC";
        return "未知";
    }

    private static string ParseBitDepth(string title)
    {
        if (Regex.IsMatch(title, @"(?:10-?bit|ma10p|hi10p)", RegexOptions.IgnoreCase)) return "10bit";
        if (Regex.IsMatch(title, @"(?:8-?bit)", RegexOptions.IgnoreCase)) return "8bit";
        return "未知";
    }

    private static string ParseSource(string title)
    {
        if (Regex.IsMatch(title, @"(?:bdrip|blu-?ray|bdmv)", RegexOptions.IgnoreCase) ||
            Regex.IsMatch(title, @"(?:^|[\[\(【_\s\-])bd(?:[\]\)】_\s\-]|$)", RegexOptions.IgnoreCase))
        {
            return "BDRip";
        }
        if (Regex.IsMatch(title, @"web-?rip", RegexOptions.IgnoreCase)) return "WebRip";
        if (Regex.IsMatch(title, @"(?:web-?dl|baha|b-global|bilibili|abema|netflix|amzn|\bcr\b)", RegexOptions.IgnoreCase))
            return "WEB-DL";
        if (Regex.IsMatch(title, @"(?:tvrip|at-x)", RegexOptions.IgnoreCase)) return "TVRip";
        return "未知";
    }

    private static (bool IsBatch, string Episode, double EpisodeNum) ParseEpisodeInfo(string title)
    {
        var chineseBatch = Regex.Match(title, @"全\s*(\d{1,3})\s*[话話集]");
        if (chineseBatch.Success || Regex.IsMatch(title, @"(?:合集|全集|\bbatch\b|\bcomplete\b)", RegexOptions.IgnoreCase))
        {
            return (true, chineseBatch.Success ? $"全{chineseBatch.Groups[1].Value}集" : "合集", 9999);
        }

        foreach (Match m in Regex.Matches(
            title,
            @"(?:^|[\[\(【\s\-_])(\d{1,3})\s*[-~～]\s*(\d{1,3})(?:v\d)?(?:[\]\)】\s\-_]|$)",
            RegexOptions.IgnoreCase))
        {
            var start = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var end = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (end > start && end <= 500 && start <= 500)
            {
                return (true, $"{start:D2}-{end:D2}", 9999);
            }
        }

        var stripped = Regex.Replace(title, @"\b(?:2160|1920|1280|1080|720|576|480|3840|848)[pi]?\b", " ", RegexOptions.IgnoreCase);
        stripped = Regex.Replace(stripped, @"\b(?:x|h\.?)(?:264|265)\b", " ", RegexOptions.IgnoreCase);
        stripped = Regex.Replace(stripped, @"\b(?:10|8)-?bit\b", " ", RegexOptions.IgnoreCase);
        stripped = Regex.Replace(stripped, @"\b20[12]\d\b", " ");
        stripped = SizeStripRe.Replace(stripped, " ");

        string[] patterns =
        {
            @"第\s*(\d{1,3}(?:\.\d)?)\s*[话話集]",
            @"(?:^|[\s\[\(【\-_])(?:EP|E)(\d{1,3}(?:\.\d)?)(?:v\d)?(?:[\s\]\)】\-_.]|$)",
            @"\s-\s+(\d{1,3}(?:\.\d)?)(?:v\d)?(?=\s|\[|【|\(|$)",
            @"[\[\(【](\d{1,3}(?:\.\d)?)(?:v\d)?[\]\)】]"
        };

        foreach (var pat in patterns)
        {
            var m = Regex.Match(stripped, pat, RegexOptions.IgnoreCase);
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var num))
            {
                if (num >= 0 && num <= 1500)
                {
                    string label;
                    if (Math.Abs(num - Math.Round(num)) < 0.0001)
                    {
                        label = ((int)Math.Round(num)).ToString("D2", CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        var parts = num.ToString(CultureInfo.InvariantCulture).Split('.');
                        label = $"{parts[0].PadLeft(2, '0')}.{parts[1]}";
                    }
                    return (false, label, num);
                }
            }
        }

        if (Regex.IsMatch(title, @"\b(?:OVA\d*|OAD\d*|SP\d*|Special\d*)\b", RegexOptions.IgnoreCase))
        {
            var sp = Regex.Match(title, @"\b(OVA|OAD|SP)(\d*)\b", RegexOptions.IgnoreCase);
            var label = sp.Success ? $"{sp.Groups[1].Value.ToUpperInvariant()}{sp.Groups[2].Value}" : "SP";
            return (false, label, 9000);
        }

        if (Regex.IsMatch(title, @"(?:剧场版|劇場版|\bMovie\b)", RegexOptions.IgnoreCase))
        {
            return (false, "剧场版", 9100);
        }

        return (false, "", 10000);
    }

    public static void ApplyMetadata(TorrentItem item, string? fallbackSubgroup = null)
    {
        var title = (item.Title ?? "").Trim();
        item.Title = title;
        item.Subgroup = !string.IsNullOrWhiteSpace(fallbackSubgroup)
            ? fallbackSubgroup.Trim()
            : ExtractSubgroupFromTitle(title);
        item.Resolution = ParseResolution(title);
        (item.Format, item.FormatInferred) = ParseFormat(title);
        item.SubtitleLang = ParseSubtitleLang(title);
        item.SubtitleType = ParseSubtitleType(title);
        item.Codec = ParseCodec(title);
        item.BitDepth = ParseBitDepth(title);
        item.Source = ParseSource(title);
        (item.IsBatch, item.Episode, item.EpisodeNum) = ParseEpisodeInfo(title);
    }

    public static List<TorrentItem> DeduplicateAndEnrich(IEnumerable<TorrentItem> rawItems)
    {
        var map = new Dictionary<string, TorrentItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in rawItems)
        {
            if (raw == null || string.IsNullOrWhiteSpace(raw.Title)) continue;

            var hash = ExtractInfoHash(raw.InfoHash);
            if (string.IsNullOrEmpty(hash)) hash = ExtractInfoHash(raw.Magnet);
            if (string.IsNullOrEmpty(hash)) hash = ExtractInfoHash(raw.EpisodeUrl);
            if (string.IsNullOrEmpty(hash)) hash = ExtractInfoHash(raw.TorrentUrl);

            var key = !string.IsNullOrEmpty(hash) ? hash : raw.Title.Trim().ToLowerInvariant();
            var candidate = new TorrentItem
            {
                Id = key,
                InfoHash = hash,
                Title = raw.Title.Trim(),
                TorrentUrl = raw.TorrentUrl ?? "",
                EpisodeUrl = raw.EpisodeUrl ?? "",
                SizeBytes = raw.SizeBytes > 0 ? raw.SizeBytes : ParseSizeToBytes(raw.Size),
                Size = !string.IsNullOrWhiteSpace(raw.Size) ? raw.Size : FormatBytes(raw.SizeBytes),
                PubDate = raw.PubDate ?? "",
                PubTimestamp = raw.PubTimestamp,
                SubgroupId = raw.SubgroupId ?? ""
            };

            if (candidate.PubTimestamp == 0 && !string.IsNullOrWhiteSpace(candidate.PubDate) &&
                DateTimeOffset.TryParse(candidate.PubDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dto))
            {
                candidate.PubTimestamp = dto.ToUnixTimeMilliseconds();
            }

            candidate.Magnet = BuildMagnetLink(raw.Magnet, hash, candidate.Title);
            ApplyMetadata(candidate, raw.Subgroup);

            if (!map.TryGetValue(key, out var existing))
            {
                map[key] = candidate;
            }
            else
            {
                if ((string.IsNullOrWhiteSpace(existing.Subgroup) || existing.Subgroup == "未知字幕组") &&
                    candidate.Subgroup != "未知字幕组")
                {
                    existing.Subgroup = candidate.Subgroup;
                }
                if (string.IsNullOrEmpty(existing.SubgroupId) && !string.IsNullOrEmpty(candidate.SubgroupId))
                {
                    existing.SubgroupId = candidate.SubgroupId;
                }
                if (string.IsNullOrEmpty(existing.Size) && !string.IsNullOrEmpty(candidate.Size))
                {
                    existing.Size = candidate.Size;
                }
                if (existing.SizeBytes == 0 && candidate.SizeBytes > 0)
                {
                    existing.SizeBytes = candidate.SizeBytes;
                }
                if (string.IsNullOrEmpty(existing.PubDate) && !string.IsNullOrEmpty(candidate.PubDate))
                {
                    existing.PubDate = candidate.PubDate;
                    existing.PubTimestamp = candidate.PubTimestamp;
                }
                if (string.IsNullOrEmpty(existing.TorrentUrl) && !string.IsNullOrEmpty(candidate.TorrentUrl))
                {
                    existing.TorrentUrl = candidate.TorrentUrl;
                }
                if (string.IsNullOrEmpty(existing.EpisodeUrl) && !string.IsNullOrEmpty(candidate.EpisodeUrl))
                {
                    existing.EpisodeUrl = candidate.EpisodeUrl;
                }
                if (!string.IsNullOrEmpty(candidate.Magnet) && candidate.Magnet.Length > (existing.Magnet ?? "").Length)
                {
                    existing.Magnet = candidate.Magnet;
                }
            }
        }

        return new List<TorrentItem>(map.Values);
    }
}
