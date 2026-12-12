using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using MikanMagnetApp.Models;

namespace MikanMagnetApp.Services;

public sealed record SearchResponse(
    string Query,
    string UsedSource,
    List<string> Warnings,
    List<BangumiCard> Bangumis,
    List<TorrentItem> Items);

public sealed record BangumiDetailResponse(
    string BangumiId,
    string Title,
    string CoverPath,
    string CoverUrl,
    string PageUrl,
    List<string> Warnings,
    List<TorrentItem> Items);

public sealed record SeasonBangumisResponse(
    int Year,
    string Season,
    List<BangumiCard> Bangumis,
    List<string> Warnings);

public sealed record ConnectionTestResult(
    bool Ok,
    int StatusCode,
    long LatencyMs,
    string Message);

public sealed class MikanService : IDisposable
{
    private readonly ConcurrentDictionary<string, BitmapImage> _coverCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly PosterCacheService _diskCache;
    private AppConfig _config;
    private HttpClient _httpClient;

    public MikanService(AppConfig config, PosterCacheService? diskCache = null)
    {
        _config = config.Clone();
        _diskCache = diskCache ?? new PosterCacheService();
        _httpClient = CreateHttpClient(_config);
    }

    public PosterCacheService DiskCache => _diskCache;

    public void ClearCoverMemoryCache() => _coverCache.Clear();

    public BitmapImage? TryGetCachedCoverInMemory(string? coverUrl)
    {
        var key = PosterCacheService.BuildCoverCacheKey(coverUrl);
        if (string.IsNullOrEmpty(key)) return null;
        return _coverCache.TryGetValue(key, out var bmp) ? bmp : null;
    }

    public void UpdateConfig(AppConfig config)
    {
        var old = _httpClient;
        _config = config.Clone();
        _httpClient = CreateHttpClient(_config);
        old.Dispose();
    }

    private static HttpClient CreateHttpClient(AppConfig cfg)
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };

        if (cfg.ProxyMode == "direct")
        {
            handler.UseProxy = false;
        }
        else if (cfg.ProxyMode == "custom" && !string.IsNullOrWhiteSpace(cfg.ProxyUrl))
        {
            handler.UseProxy = true;
            handler.Proxy = new WebProxy(cfg.ProxyUrl);
        }
        else
        {
            handler.UseProxy = true;
            handler.Proxy = HttpClient.DefaultProxy;
        }

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(Math.Clamp(cfg.TimeoutSeconds, 3, 120))
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("zh-CN,zh;q=0.9,en;q=0.8");
        return client;
    }

    private async Task<string> FetchStringAsync(string url, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
        using var res = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"HTTP {(int)res.StatusCode}: 访问 {url} 返回异常状态");
        }
        return await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }

    private static Exception FriendlyNetworkError(Exception ex, AppConfig cfg)
    {
        if (ex is TaskCanceledException)
        {
            return new TimeoutException($"请求 {cfg.BaseUrl} 超时。若当前网络无法直连，请点击右上角「网络设置」切换镜像站 (mikanime.tv) 或检查代理设置。");
        }
        if (ex is HttpRequestException httpEx)
        {
            return new Exception($"网络请求失败 ({httpEx.Message})。可在右上角「网络设置」切换镜像站 (mikanime.tv) 或调整代理模式。");
        }
        return ex;
    }

    public async Task<SearchResponse> SearchAsync(string query, string sourceMode = "auto", CancellationToken ct = default)
    {
        var trimmed = (query ?? "").Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ArgumentException("请输入要搜索的番剧名称");
        }

        var cfg = _config;
        var baseUrl = cfg.BaseUrl;
        var encoded = Uri.EscapeDataString(trimmed);
        var htmlUrl = $"{baseUrl}/Home/Search?searchstr={encoded}";
        var rssUrl = $"{baseUrl}/RSS/Search?searchstr={encoded}";

        var bangumis = new List<BangumiCard>();
        var rawItems = new List<TorrentItem>();
        var warnings = new List<string>();
        var usedSource = sourceMode;

        try
        {
            if (sourceMode == "rss")
            {
                var xml = await FetchStringAsync(rssUrl, ct).ConfigureAwait(false);
                rawItems.AddRange(MikanParser.ParseRssXml(xml, baseUrl));
                usedSource = "rss";
            }
            else if (sourceMode == "html")
            {
                var html = await FetchStringAsync(htmlUrl, ct).ConfigureAwait(false);
                var parsed = MikanParser.ParseSearchHtml(html, baseUrl);
                bangumis = parsed.Bangumis;
                rawItems.AddRange(parsed.Items);
                usedSource = "html";
            }
            else
            {
                var htmlFailed = false;
                Exception? htmlErr = null;
                try
                {
                    var html = await FetchStringAsync(htmlUrl, ct).ConfigureAwait(false);
                    var parsed = MikanParser.ParseSearchHtml(html, baseUrl);
                    bangumis = parsed.Bangumis;
                    rawItems.AddRange(parsed.Items);
                    usedSource = "html";
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    htmlFailed = true;
                    htmlErr = ex;
                }

                if (htmlFailed || rawItems.Count == 0)
                {
                    try
                    {
                        var xml = await FetchStringAsync(rssUrl, ct).ConfigureAwait(false);
                        var rssItems = MikanParser.ParseRssXml(xml, baseUrl);
                        if (rssItems.Count > 0)
                        {
                            rawItems.AddRange(rssItems);
                            usedSource = htmlFailed ? "rss" : "html+rss";
                        }
                        if (htmlFailed && htmlErr != null)
                        {
                            warnings.Add($"网页搜索异常，已自动回退至 RSS：{FriendlyNetworkError(htmlErr, cfg).Message}");
                        }
                    }
                    catch (Exception rssErr)
                    {
                        if (htmlFailed)
                        {
                            throw FriendlyNetworkError(htmlErr ?? rssErr, cfg);
                        }
                    }
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw FriendlyNetworkError(ex, cfg);
        }

        var items = TorrentMetadataParser.DeduplicateAndEnrich(rawItems);
        return new SearchResponse(trimmed, usedSource, warnings, bangumis, items);
    }

    public async Task<SeasonBangumisResponse> GetSeasonBangumisAsync(int year, string seasonStr, CancellationToken ct = default)
    {
        var cfg = _config;
        var baseUrl = cfg.BaseUrl;
        var season = string.IsNullOrWhiteSpace(seasonStr) ? MikanParser.GetDefaultSeason(DateTime.Now).Season : seasonStr.Trim();
        var seasonLabel = $"{year} {season}";
        var warnings = new List<string>();

        try
        {
            var url = $"{baseUrl}/Home/BangumiCoverFlowByDayOfWeek?year={year}&seasonStr={Uri.EscapeDataString(season)}";
            var cards = new List<BangumiCard>();
            Exception? seasonErr = null;
            try
            {
                var html = await FetchStringAsync(url, ct).ConfigureAwait(false);
                cards = MikanParser.ParseSeasonBangumisHtml(html, baseUrl, seasonLabel);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                seasonErr = ex;
            }

            if (cards.Count == 0)
            {
                var (defYear, defSeason) = MikanParser.GetDefaultSeason(DateTime.Now);
                if (year == defYear && string.Equals(season, defSeason, StringComparison.Ordinal))
                {
                    var homeHtml = await FetchStringAsync($"{baseUrl}/", ct).ConfigureAwait(false);
                    cards = MikanParser.ParseSeasonBangumisHtml(homeHtml, baseUrl, seasonLabel);
                    if (seasonErr != null && cards.Count > 0)
                    {
                        warnings.Add($"季度接口异常，已回退至首页番组：{FriendlyNetworkError(seasonErr, cfg).Message}");
                    }
                }
                else if (seasonErr != null)
                {
                    throw seasonErr;
                }
            }

            return new SeasonBangumisResponse(year, season, cards, warnings);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw FriendlyNetworkError(ex, cfg);
        }
    }

    public async Task<BangumiDetailResponse> GetBangumiDetailAsync(string bangumiId, bool expandAll = true, CancellationToken ct = default)
    {
        var cfg = _config;
        var baseUrl = cfg.BaseUrl;
        var warnings = new List<string>();

        try
        {
            var html = await FetchStringAsync($"{baseUrl}/Home/Bangumi/{bangumiId}", ct).ConfigureAwait(false);
            var parsed = MikanParser.ParseBangumiHtml(html, baseUrl, bangumiId);
            var rawItems = new List<TorrentItem>(parsed.Items);

            if (expandAll)
            {
                var expandable = parsed.Subgroups.Where(sg => sg.HasExpand).ToList();
                if (expandable.Count > 0)
                {
                    var tasks = expandable.Select(async sg =>
                    {
                        try
                        {
                            var expandUrl = $"{baseUrl}/Home/ExpandEpisodeTable?bangumiId={bangumiId}&subtitleGroupId={Uri.EscapeDataString(sg.Id)}&take=200";
                            var partHtml = await FetchStringAsync(expandUrl, ct).ConfigureAwait(false);
                            return (Ok: true, Subgroup: sg, Items: MikanParser.ParseEpisodeTableHtml(partHtml, baseUrl, sg.Name, sg.Id), Error: "");
                        }
                        catch (Exception ex)
                        {
                            return (Ok: false, Subgroup: sg, Items: new List<TorrentItem>(), Error: ex.Message);
                        }
                    });

                    var results = await Task.WhenAll(tasks).ConfigureAwait(false);
                    foreach (var r in results)
                    {
                        if (r.Ok) rawItems.AddRange(r.Items);
                        else warnings.Add($"字幕组「{r.Subgroup.Name}」展开剧集失败：{r.Error}");
                    }
                }
            }

            var items = TorrentMetadataParser.DeduplicateAndEnrich(rawItems);
            return new BangumiDetailResponse(parsed.BangumiId, parsed.Title, parsed.CoverPath, parsed.CoverUrl, parsed.PageUrl, warnings, items);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception htmlErr)
        {
            try
            {
                var xml = await FetchStringAsync($"{baseUrl}/RSS/Bangumi?bangumiId={bangumiId}", ct).ConfigureAwait(false);
                var items = TorrentMetadataParser.DeduplicateAndEnrich(MikanParser.ParseRssXml(xml, baseUrl));
                warnings.Add($"网页详情加载失败，已回退至 RSS：{FriendlyNetworkError(htmlErr, cfg).Message}");
                return new BangumiDetailResponse(bangumiId, $"番剧 #{bangumiId}", "", "", $"{baseUrl}/Home/Bangumi/{bangumiId}", warnings, items);
            }
            catch
            {
                throw FriendlyNetworkError(htmlErr, cfg);
            }
        }
    }

    private static BitmapImage? DecodeFrozenBitmap(byte[] bytes)
    {
        if (bytes == null || bytes.Length < 16) return null;
        try
        {
            using var ms = new MemoryStream(bytes);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 400;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public async Task<BitmapImage?> FetchCoverImageAsync(string? coverUrl, CancellationToken ct = default, bool forceRefresh = false, bool useDiskCache = true)
    {
        var cacheKey = PosterCacheService.BuildCoverCacheKey(coverUrl);
        if (string.IsNullOrEmpty(cacheKey)) return null;

        if (!forceRefresh)
        {
            if (_coverCache.TryGetValue(cacheKey, out var cached)) return cached;

            if (useDiskCache)
            {
                var diskBmp = await Task.Run(() =>
                {
                    if (_diskCache.TryReadCoverBytes(coverUrl, out var diskBytes))
                    {
                        return DecodeFrozenBitmap(diskBytes);
                    }
                    return null;
                }, ct).ConfigureAwait(false);

                if (diskBmp != null)
                {
                    _coverCache[cacheKey] = diskBmp;
                    return diskBmp;
                }
            }
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, coverUrl);
            if (Uri.TryCreate(_config.BaseUrl, UriKind.Absolute, out var baseUri))
            {
                req.Headers.Referrer = baseUri;
            }

            using var res = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode) return null;

            var bytes = await res.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            var bmp = DecodeFrozenBitmap(bytes);
            if (bmp == null) return null;

            if (useDiskCache)
            {
                _diskCache.SaveCoverBytes(coverUrl, bytes);
            }
            _coverCache[cacheKey] = bmp;
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public async Task<byte[]> DownloadTorrentBytesAsync(string torrentUrl, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, torrentUrl);
        using var res = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    public static async Task<ConnectionTestResult> TestConnectionAsync(AppConfig testConfig, CancellationToken ct = default)
    {
        using var client = CreateHttpClient(testConfig);
        var sw = Stopwatch.StartNew();
        try
        {
            using var res = await client.GetAsync($"{testConfig.BaseUrl}/", ct).ConfigureAwait(false);
            sw.Stop();
            var code = (int)res.StatusCode;
            return res.IsSuccessStatusCode
                ? new ConnectionTestResult(true, code, sw.ElapsedMilliseconds, $"连接成功 (HTTP {code}, 耗时 {sw.ElapsedMilliseconds}ms)")
                : new ConnectionTestResult(false, code, sw.ElapsedMilliseconds, $"站点返回异常状态 HTTP {code}");
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new ConnectionTestResult(false, 0, sw.ElapsedMilliseconds, FriendlyNetworkError(ex, testConfig).Message);
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
