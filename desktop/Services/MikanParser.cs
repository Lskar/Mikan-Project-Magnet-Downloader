using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MikanMagnetApp.Models;

namespace MikanMagnetApp.Services;

public sealed record SubgroupFacet(string Id, string Name, bool HasExpand);

public sealed record SearchParseResult(
    List<BangumiCard> Bangumis,
    List<SubgroupFacet> Subgroups,
    List<TorrentItem> Items);

public sealed record BangumiParseResult(
    string BangumiId,
    string Title,
    string CoverPath,
    string CoverUrl,
    string PageUrl,
    List<SubgroupFacet> Subgroups,
    List<TorrentItem> Items);

public static class MikanParser
{
    public static string DecodeHtmlEntities(string? str)
    {
        if (string.IsNullOrEmpty(str)) return "";
        var cleaned = Regex.Replace(str, @"<!\[CDATA\[([\s\S]*?)\]\]>", "$1");
        return WebUtility.HtmlDecode(cleaned);
    }

    private static string StripTags(string? html)
    {
        if (string.IsNullOrEmpty(html)) return "";
        var noTags = Regex.Replace(html, @"<[^>]+>", " ");
        return Regex.Replace(DecodeHtmlEntities(noTags), @"\s+", " ").Trim();
    }

    private static string ResolveUrl(string? relOrAbs, string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(relOrAbs)) return "";
        try
        {
            var baseUri = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
            return new Uri(baseUri, relOrAbs.Trim()).ToString();
        }
        catch
        {
            return relOrAbs;
        }
    }

    /// <summary>
    /// Normalize Mikan image URL and strip format=webp so WPF BitmapImage decodes native JPG/PNG reliably.
    /// </summary>
    public static string NormalizeCoverUrl(string? coverPath, string baseUrl)
    {
        var abs = ResolveUrl(coverPath, baseUrl);
        if (string.IsNullOrEmpty(abs)) return "";
        if (!Uri.TryCreate(abs, UriKind.Absolute, out var uri)) return abs;

        var query = uri.Query;
        if (string.IsNullOrEmpty(query) || !query.Contains("format=webp", StringComparison.OrdinalIgnoreCase))
        {
            return abs;
        }

        var parts = query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries);
        var kept = new List<string>();
        foreach (var part in parts)
        {
            if (!part.StartsWith("format=", StringComparison.OrdinalIgnoreCase))
            {
                kept.Add(part);
            }
        }

        var builder = new UriBuilder(uri)
        {
            Query = kept.Count > 0 ? string.Join("&", kept) : ""
        };
        return builder.Uri.ToString();
    }

    public static List<TorrentItem> ParseTorrentRowsFromHtml(
        string? html,
        string baseUrl,
        string defaultSubgroup = "",
        string defaultSubgroupId = "")
    {
        var rows = new List<TorrentItem>();
        if (string.IsNullOrEmpty(html)) return rows;

        foreach (Match trMatch in Regex.Matches(html, @"<tr\b[^>]*>([\s\S]*?)</tr>", RegexOptions.IgnoreCase))
        {
            var tr = trMatch.Groups[1].Value;
            if (!Regex.IsMatch(tr, @"(?:js-magnet|magnet-link-wrap|magnet:\?|/Home/Episode/)", RegexOptions.IgnoreCase))
            {
                continue;
            }

            var episodePath = "";
            var title = "";

            var wrapMatch = Regex.Match(
                tr,
                @"<a\b[^>]*class=""[^""]*magnet-link-wrap[^""]*""[^>]*href=""([^""]*)""[^>]*>([\s\S]*?)</a>",
                RegexOptions.IgnoreCase);
            if (!wrapMatch.Success)
            {
                wrapMatch = Regex.Match(
                    tr,
                    @"<a\b[^>]*href=""([^""]*)""[^>]*class=""[^""]*magnet-link-wrap[^""]*""[^>]*>([\s\S]*?)</a>",
                    RegexOptions.IgnoreCase);
            }

            if (wrapMatch.Success)
            {
                episodePath = DecodeHtmlEntities(wrapMatch.Groups[1].Value).Trim();
                title = StripTags(wrapMatch.Groups[2].Value);
            }
            else
            {
                var epMatch = Regex.Match(tr, @"<a\b[^>]*href=""(/Home/Episode/[^""]+)""[^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase);
                if (epMatch.Success)
                {
                    episodePath = DecodeHtmlEntities(epMatch.Groups[1].Value).Trim();
                    title = StripTags(epMatch.Groups[2].Value);
                }
            }

            if (string.IsNullOrWhiteSpace(title)) continue;

            var magnet = "";
            var clipMatch = Regex.Match(tr, @"data-clipboard-text=""(magnet:[^""]+)""", RegexOptions.IgnoreCase);
            if (clipMatch.Success)
            {
                magnet = DecodeHtmlEntities(clipMatch.Groups[1].Value).Trim();
            }
            else
            {
                var hrefMag = Regex.Match(tr, @"href=""(magnet:[^""]+)""", RegexOptions.IgnoreCase);
                if (hrefMag.Success)
                {
                    magnet = DecodeHtmlEntities(hrefMag.Groups[1].Value).Trim();
                }
            }

            var torrentPath = "";
            var dlMatch = Regex.Match(tr, @"href=""(/Download/[^""]+\.torrent(?:\?[^""]*)?)""", RegexOptions.IgnoreCase);
            if (dlMatch.Success)
            {
                torrentPath = DecodeHtmlEntities(dlMatch.Groups[1].Value).Trim();
            }

            var size = "";
            var pubDate = "";
            foreach (Match td in Regex.Matches(tr, @"<td\b[^>]*>([\s\S]*?)</td>", RegexOptions.IgnoreCase))
            {
                var cellText = StripTags(td.Groups[1].Value);
                if (string.IsNullOrEmpty(cellText)) continue;
                if (string.IsNullOrEmpty(size) &&
                    Regex.IsMatch(cellText, @"^\d+(?:\.\d+)?\s*(?:B|KB|MB|GB|TB|KiB|MiB|GiB|TiB)$", RegexOptions.IgnoreCase))
                {
                    size = cellText;
                    continue;
                }
                if (string.IsNullOrEmpty(pubDate))
                {
                    var dateM = Regex.Match(cellText, @"\d{4}[/-]\d{1,2}[/-]\d{1,2}(?:\s+\d{1,2}:\d{2}(?::\d{2})?)?");
                    if (dateM.Success) pubDate = dateM.Value;
                }
            }

            var hash = TorrentMetadataParser.ExtractInfoHash(magnet);
            if (string.IsNullOrEmpty(hash)) hash = TorrentMetadataParser.ExtractInfoHash(episodePath);
            if (string.IsNullOrEmpty(hash)) hash = TorrentMetadataParser.ExtractInfoHash(torrentPath);

            var normalizedMagnet = TorrentMetadataParser.BuildMagnetLink(magnet, hash, title);
            if (string.IsNullOrEmpty(normalizedMagnet)) continue;

            rows.Add(new TorrentItem
            {
                Title = title,
                InfoHash = hash,
                Magnet = normalizedMagnet,
                TorrentUrl = ResolveUrl(torrentPath, baseUrl),
                EpisodeUrl = ResolveUrl(episodePath, baseUrl),
                Size = size,
                SizeBytes = TorrentMetadataParser.ParseSizeToBytes(size),
                PubDate = pubDate,
                Subgroup = defaultSubgroup,
                SubgroupId = defaultSubgroupId
            });
        }

        return rows;
    }

    /// <summary>
    /// Maps a date to Mikan's default broadcast season label ("冬" | "春" | "夏" | "秋").
    /// </summary>
    public static (int Year, string Season) GetDefaultSeason(DateTime date)
    {
        var season = date.Month switch
        {
            <= 3 => "冬",
            <= 6 => "春",
            <= 9 => "夏",
            _ => "秋"
        };
        return (date.Year, season);
    }

    public static int GetSeasonOrder(string? season) => season?.Trim() switch
    {
        "冬" => 0,
        "春" => 1,
        "夏" => 2,
        "秋" => 3,
        _ => -1
    };

    public static bool IsLatestOrFutureSeason(int year, string? season, DateTime now)
    {
        var (defYear, defSeason) = GetDefaultSeason(now);
        if (year > defYear) return true;
        if (year < defYear) return false;
        return GetSeasonOrder(season) >= GetSeasonOrder(defSeason);
    }

    public static bool IsHistoricalSeason(int year, string? season, DateTime now) =>
        !IsLatestOrFutureSeason(year, season, now);

    private static BangumiCard? TryParseBangumiListItem(string block, string baseUrl, string seasonLabel = "")
    {
        var idMatch = Regex.Match(block, @"href=""(/Home/Bangumi/(\d+))""", RegexOptions.IgnoreCase);
        if (!idMatch.Success) return null;

        var id = idMatch.Groups[2].Value;
        var coverMatch = Regex.Match(block, @"data-src=""([^""]*/images/[^""]+)""", RegexOptions.IgnoreCase);
        if (!coverMatch.Success) coverMatch = Regex.Match(block, @"src=""([^""]*/images/[^""]+)""", RegexOptions.IgnoreCase);
        if (!coverMatch.Success) coverMatch = Regex.Match(block, @"url\(['""]?([^'"")\s]*/images/[^'"")\s]+)['""]?\)", RegexOptions.IgnoreCase);

        var titleAttr = Regex.Match(block, @"class=""[^""]*an-text[^""]*""[^>]*title=""([^""]+)""", RegexOptions.IgnoreCase);
        if (!titleAttr.Success) titleAttr = Regex.Match(block, @"title=""([^""]+)""[^>]*class=""[^""]*an-text[^""]*""", RegexOptions.IgnoreCase);
        var anTextInner = Regex.Match(block, @"class=""[^""]*an-text[^""]*""[^>]*>([\s\S]*?)</[^>]+>", RegexOptions.IgnoreCase);
        var anchorTitle = Regex.Match(block, @"<a\b[^>]*title=""([^""]+)""", RegexOptions.IgnoreCase);

        var title = titleAttr.Success ? DecodeHtmlEntities(titleAttr.Groups[1].Value).Trim()
            : anTextInner.Success ? StripTags(anTextInner.Groups[1].Value)
            : anchorTitle.Success ? DecodeHtmlEntities(anchorTitle.Groups[1].Value).Trim()
            : $"番剧 #{id}";

        var updateMatch = Regex.Match(block, @"class=""[^""]*date-text[^""]*""[^>]*>([\s\S]*?)</div>", RegexOptions.IgnoreCase);
        var updateText = updateMatch.Success ? StripTags(updateMatch.Groups[1].Value) : "";

        var coverPath = coverMatch.Success ? DecodeHtmlEntities(coverMatch.Groups[1].Value).Trim() : "";
        return new BangumiCard
        {
            Id = id,
            Title = title,
            CoverPath = coverPath,
            CoverUrl = NormalizeCoverUrl(coverPath, baseUrl),
            PageUrl = ResolveUrl($"/Home/Bangumi/{id}", baseUrl),
            UpdateText = updateText,
            SeasonLabel = seasonLabel
        };
    }

    /// <summary>
    /// Parses Mikan homepage / seasonal poster flow HTML into a deduplicated flat list of bangumi cards (no weekday repeats).
    /// </summary>
    public static List<BangumiCard> ParseSeasonBangumisHtml(string? html, string baseUrl, string seasonLabel = "")
    {
        var source = html ?? "";
        var bangumis = new List<BangumiCard>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match m in Regex.Matches(source, @"<li\b[^>]*>[\s\S]*?</li>", RegexOptions.IgnoreCase))
        {
            var card = TryParseBangumiListItem(m.Value, baseUrl, seasonLabel);
            if (card != null && seenIds.Add(card.Id))
            {
                bangumis.Add(card);
            }
        }

        return bangumis;
    }

    public static SearchParseResult ParseSearchHtml(string? html, string baseUrl)
    {
        var source = html ?? "";
        var bangumis = new List<BangumiCard>();
        var seenBangumis = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match m in Regex.Matches(source, @"<li\b[^>]*>[\s\S]*?href=""(/Home/Bangumi/(\d+))""[\s\S]*?</li>", RegexOptions.IgnoreCase))
        {
            var card = TryParseBangumiListItem(m.Value, baseUrl);
            if (card != null && seenBangumis.Add(card.Id))
            {
                bangumis.Add(card);
            }
        }

        if (bangumis.Count == 0)
        {
            foreach (Match m in Regex.Matches(source, @"<a\b[^>]*href=""(/Home/Bangumi/(\d+))""[^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase))
            {
                var id = m.Groups[2].Value;
                if (!seenBangumis.Add(id)) continue;
                var titleAttr = Regex.Match(m.Value, @"title=""([^""]+)""", RegexOptions.IgnoreCase);
                var title = titleAttr.Success ? DecodeHtmlEntities(titleAttr.Groups[1].Value).Trim() : StripTags(m.Groups[3].Value);
                if (string.IsNullOrWhiteSpace(title)) title = $"番剧 #{id}";
                bangumis.Add(new BangumiCard
                {
                    Id = id,
                    Title = title,
                    PageUrl = ResolveUrl($"/Home/Bangumi/{id}", baseUrl)
                });
            }
        }

        var subgroups = new List<SubgroupFacet>();
        var seenSg = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(source, @"<a\b[^>]*href=""[^""]*subgroupid=(\d+)[^""]*""[^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase))
        {
            var id = m.Groups[1].Value;
            var name = StripTags(m.Groups[2].Value);
            if (!string.IsNullOrEmpty(name) && seenSg.Add(id))
            {
                subgroups.Add(new SubgroupFacet(id, name, false));
            }
        }

        var items = ParseTorrentRowsFromHtml(source, baseUrl);
        return new SearchParseResult(bangumis, subgroups, items);
    }

    public static BangumiParseResult ParseBangumiHtml(string? html, string baseUrl, string bangumiId)
    {
        var source = html ?? "";

        var titleMatch = Regex.Match(source, @"<p\b[^>]*class=""[^""]*bangumi-title[^""]*""[^>]*>([\s\S]*?)</p>", RegexOptions.IgnoreCase);
        if (!titleMatch.Success) titleMatch = Regex.Match(source, @"<title>([\s\S]*?)</title>", RegexOptions.IgnoreCase);
        var title = titleMatch.Success ? StripTags(titleMatch.Groups[1].Value) : $"番剧 #{bangumiId}";
        title = Regex.Replace(title, @"\s*-\s*Mikan Project.*$", "", RegexOptions.IgnoreCase).Trim();

        var coverMatch = Regex.Match(source, @"class=""[^""]*bangumi-poster[^""]*""[^>]*style=""[^""]*url\(['""]?([^'"")\s]+)['""]?\)", RegexOptions.IgnoreCase);
        if (!coverMatch.Success) coverMatch = Regex.Match(source, @"data-src=""([^""]*/images/[^""]+)""", RegexOptions.IgnoreCase);
        if (!coverMatch.Success) coverMatch = Regex.Match(source, @"src=""([^""]*/images/[^""]+)""", RegexOptions.IgnoreCase);
        var coverPath = coverMatch.Success ? DecodeHtmlEntities(coverMatch.Groups[1].Value).Trim() : "";

        var headingMatches = Regex.Matches(source, @"<div\b[^>]*class=""[^""]*subgroup-text[^""]*""[^>]*id=""(\d+)""[^>]*>", RegexOptions.IgnoreCase);
        var subgroups = new List<SubgroupFacet>();
        var items = new List<TorrentItem>();

        if (headingMatches.Count > 0)
        {
            for (int i = 0; i < headingMatches.Count; i++)
            {
                var current = headingMatches[i];
                var sgId = current.Groups[1].Value;
                var startIdx = current.Index;
                var endIdx = i + 1 < headingMatches.Count ? headingMatches[i + 1].Index : source.Length;
                var slice = source.Substring(startIdx, endIdx - startIdx);

                var headCloseIdx = slice.IndexOf("</div>", StringComparison.OrdinalIgnoreCase);
                var headLen = headCloseIdx > current.Length ? headCloseIdx - current.Length : Math.Min(300, slice.Length - current.Length);
                var headInner = slice.Substring(current.Length, Math.Max(0, headLen));

                var groupLink = Regex.Match(headInner, @"<a\b[^>]*href=""[^""]*(?:PublishGroup|subgroup)[^""]*""[^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase);
                if (!groupLink.Success) groupLink = Regex.Match(headInner, @"<a\b[^>]*>([^<]+)</a>", RegexOptions.IgnoreCase);

                var sgName = groupLink.Success ? StripTags(groupLink.Groups[1].Value) : StripTags(headInner);
                sgName = Regex.Replace(sgName, @"\s*(?:RSS|订阅).*$", "", RegexOptions.IgnoreCase).Trim();
                if (string.IsNullOrEmpty(sgName)) sgName = $"字幕组 #{sgId}";

                var hasExpand = Regex.IsMatch(slice, @"js-expand-episode|ExpandEpisodeTable", RegexOptions.IgnoreCase);
                subgroups.Add(new SubgroupFacet(sgId, sgName, hasExpand));

                items.AddRange(ParseTorrentRowsFromHtml(slice, baseUrl, sgName, sgId));
            }
        }
        else
        {
            items.AddRange(ParseTorrentRowsFromHtml(source, baseUrl));
        }

        return new BangumiParseResult(
            bangumiId,
            title,
            coverPath,
            NormalizeCoverUrl(coverPath, baseUrl),
            ResolveUrl($"/Home/Bangumi/{bangumiId}", baseUrl),
            subgroups,
            items);
    }

    public static List<TorrentItem> ParseEpisodeTableHtml(string? html, string baseUrl, string subgroupName = "", string subgroupId = "") =>
        ParseTorrentRowsFromHtml(html, baseUrl, subgroupName, subgroupId);

    public static List<TorrentItem> ParseRssXml(string? xml, string baseUrl)
    {
        var items = new List<TorrentItem>();
        if (string.IsNullOrWhiteSpace(xml)) return items;

        var doc = XDocument.Parse(xml);
        foreach (var node in doc.Descendants("item"))
        {
            var title = (node.Element("title")?.Value ?? "").Trim();
            if (string.IsNullOrEmpty(title)) continue;

            var link = (node.Element("link")?.Value ?? "").Trim();
            var enclosure = node.Element("enclosure");
            var torrentUrl = enclosure?.Attribute("url")?.Value?.Trim() ?? "";
            long lengthBytes = 0;
            if (long.TryParse(enclosure?.Attribute("length")?.Value, out var encLen))
            {
                lengthBytes = encLen;
            }

            string magnetNode = "";
            string rawPubDate = node.Element("pubDate")?.Value?.Trim() ?? "";

            foreach (var child in node.Elements())
            {
                if (child.Name.LocalName.Equals("magnetURI", StringComparison.OrdinalIgnoreCase))
                {
                    magnetNode = child.Value.Trim();
                }
                else if (child.Name.LocalName.Equals("torrent", StringComparison.OrdinalIgnoreCase))
                {
                    if (lengthBytes == 0)
                    {
                        var lenEl = child.Element(child.Name.Namespace + "contentLength") ?? child.Element("contentLength");
                        if (lenEl != null && long.TryParse(lenEl.Value.Trim(), out var cLen))
                        {
                            lengthBytes = cLen;
                        }
                    }
                    if (string.IsNullOrEmpty(rawPubDate))
                    {
                        var pubEl = child.Element(child.Name.Namespace + "pubDate") ?? child.Element("pubDate");
                        if (pubEl != null) rawPubDate = pubEl.Value.Trim();
                    }
                }
            }

            var hash = TorrentMetadataParser.ExtractInfoHash(magnetNode);
            if (string.IsNullOrEmpty(hash)) hash = TorrentMetadataParser.ExtractInfoHash(link);
            if (string.IsNullOrEmpty(hash)) hash = TorrentMetadataParser.ExtractInfoHash(torrentUrl);

            var magnet = TorrentMetadataParser.BuildMagnetLink(magnetNode, hash, title);
            if (string.IsNullOrEmpty(magnet)) continue;

            var pubDate = rawPubDate;
            long pubTs = 0;
            if (!string.IsNullOrEmpty(rawPubDate) && DateTimeOffset.TryParse(rawPubDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
            {
                var local = dto.ToLocalTime();
                pubDate = local.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
                pubTs = dto.ToUnixTimeMilliseconds();
            }

            items.Add(new TorrentItem
            {
                Title = title,
                InfoHash = hash,
                Magnet = magnet,
                TorrentUrl = ResolveUrl(torrentUrl, baseUrl),
                EpisodeUrl = ResolveUrl(link, baseUrl),
                Size = TorrentMetadataParser.FormatBytes(lengthBytes),
                SizeBytes = lengthBytes,
                PubDate = pubDate,
                PubTimestamp = pubTs
            });
        }

        return items;
    }
}
