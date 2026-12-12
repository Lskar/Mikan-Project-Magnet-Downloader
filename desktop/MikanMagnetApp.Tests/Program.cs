using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Xml.Linq;
using MikanMagnetApp.Models;
using MikanMagnetApp.Services;

const string HashA = "1111111111111111111111111111111111111111";
const string HashB = "2222222222222222222222222222222222222222";
const string HashC = "3333333333333333333333333333333333333333";
const string HashD = "4444444444444444444444444444444444444444";

void AssertEq<T>(T actual, T expected, string label)
{
    if (!EqualityComparer<T>.Default.Equals(actual, expected))
    {
        throw new Exception($"Assertion failed [{label}]: expected '{expected}', got '{actual}'");
    }
}

void AssertTrue(bool cond, string label)
{
    if (!cond) throw new Exception($"Assertion failed [{label}]: expected true");
}

void AssertThrows<TEx>(Action action, string label) where TEx : Exception
{
    try
    {
        action();
    }
    catch (TEx)
    {
        return;
    }
    throw new Exception($"Assertion failed [{label}]: expected exception {typeof(TEx).Name}");
}

// 1. Metadata tests (15 fansub titles)
{
    var cases = new[]
    {
        ("[LoliHouse] 葬送的芙莉莲 / Sousou no Frieren - 01 [WebRip 1080p HEVC-10bit AAC][简繁内封字幕]", "LoliHouse", "1080p", "MKV", true, "简繁", "内封", "HEVC", "WebRip", "01", false),
        ("[ANi] 败犬女主太多了！ - 12 [1080P][Baha][WEB-DL][AAC AVC][CHT][MP4]", "ANi", "1080p", "MP4", false, "繁中", "未知", "AVC", "WEB-DL", "12", false),
        ("【喵萌奶茶屋】\u260510月新番\u2605[胆大党 / Dan Da Dan][03][1080p][简日双语][招募翻译]", "喵萌奶茶屋", "1080p", "未知", false, "简中", "未知", "未知", "未知", "03", false),
        ("[桜都字幕组] 孤独摇滚！ / Bocchi the Rock! [01-12 合集][1080p][简繁外挂][MKV]", "桜都字幕组", "1080p", "MKV", false, "简繁", "外挂", "未知", "未知", "合集", true),
        ("[北宇治字幕组] 吹响！上低音号 第三季 - 07.5 [WebRip][HEVC_AAC][1080p][CHS_JP][MP4]", "北宇治字幕组", "1080p", "MP4", false, "简中", "未知", "HEVC", "WebRip", "07.5", false),
        ("【幻樱字幕组】【7月新番】某部新番 第08话 1080P MP4 简日内嵌", "幻樱字幕组", "1080p", "MP4", false, "简中", "内嵌", "未知", "未知", "08", false),
        ("[VCB-Studio] Violet Evergarden [Ma10p_1080p][BDRip][x265_flac][简繁内封]", "VCB-Studio", "1080p", "MKV", true, "简繁", "内封", "HEVC", "BDRip", "", false),
        ("[Lilith-Raws] MyGO!!!!! - 05 [Baha][WEB-DL][1080p][AVC AAC][CHT][MKV]", "Lilith-Raws", "1080p", "MKV", false, "繁中", "未知", "AVC", "WEB-DL", "05", false),
        ("[SweetSub] 剧场版 少女歌剧 [BDRip][2160p 4K][HEVC 10bit][JPSC&JPTC][MKV]", "SweetSub", "2160p", "MKV", false, "简繁", "未知", "HEVC", "BDRip", "剧场版", false),
        ("[Kamigami] Sample Anime - OVA [720p][x264][GB&BIG5][MKV]", "Kamigami", "720p", "MKV", false, "简繁", "未知", "AVC", "未知", "OVA", false),
        ("[Snow-Raws] Example Show SP1 [BDRip][1080p][AV1][RAW]", "Snow-Raws", "1080p", "未知", false, "无字/生肉", "未知", "AV1", "BDRip", "SP1", false),
        ("[ReinForce] Soundtracks & Bonus DISCS SCREEN [BDRip 1920x1080 x264 FLAC][1.5GB][无字]", "ReinForce", "1080p", "未知", false, "无字/生肉", "未知", "AVC", "BDRip", "", false),
        ("[YUI-7] Example Anime - EP04 [1080p][TVRip][1.8 GB]", "YUI-7", "1080p", "未知", false, "未知", "未知", "未知", "TVRip", "04", false),
        ("[BeanSub] 某番剧 全12话 [1080p][BIG5][MP4]", "BeanSub", "1080p", "MP4", false, "繁中", "未知", "未知", "未知", "全12集", true),
        ("[Nekomoe kissaten] Frieren - 09v2 [1080p][JPSC][WebRip][HEVC]", "Nekomoe kissaten", "1080p", "未知", false, "简中", "未知", "HEVC", "WebRip", "09", false),
        ("[LoliHouse] 最强的职业不是勇者也不是贤者好像是鉴定士(暂定)的样子？ / Kanteishi (Kari) [01-12 合集][WebRip 1080p HEVC-10bit AAC][无中字][Fin]", "LoliHouse", "1080p", "未知", false, "无字/生肉", "未知", "HEVC", "WebRip", "合集", true),
        ("六四位元字幕组\u2605最强的职业不是勇者也不是贤者好像是鉴定士（暂）的样子 Saikyou no Shokugyou wa Yuusha demo Kenja demo Naku Kanteishi (Kari) Rashii desu yo\u260501~12(完)\u26051920x1080\u2605AVC AAC MP4\u2605繁体中文(全修正合集+ass字幕)", "六四位元字幕组", "1080p", "MP4", false, "繁中", "未知", "AVC", "未知", "合集", true)
    };

    foreach (var tc in cases)
    {
        var item = new TorrentItem { Title = tc.Item1 };
        TorrentMetadataParser.ApplyMetadata(item);
        AssertEq(item.Subgroup, tc.Item2, $"Subgroup: {tc.Item1}");
        AssertEq(item.Resolution, tc.Item3, $"Resolution: {tc.Item1}");
        AssertEq(item.Format, tc.Item4, $"Format: {tc.Item1}");
        AssertEq(item.FormatInferred, tc.Item5, $"FormatInferred: {tc.Item1}");
        AssertEq(item.SubtitleLang, tc.Item6, $"SubtitleLang: {tc.Item1}");
        AssertEq(item.SubtitleType, tc.Item7, $"SubtitleType: {tc.Item1}");
        AssertEq(item.Codec, tc.Item8, $"Codec: {tc.Item1}");
        AssertEq(item.Source, tc.Item9, $"Source: {tc.Item1}");
        AssertEq(item.Episode, tc.Item10, $"Episode: {tc.Item1}");
        AssertEq(item.IsBatch, tc.Item11, $"IsBatch: {tc.Item1}");
    }
    Console.WriteLine("[PASS] TorrentMetadataParser (15 real fansub titles)");
}

// 2. Magnet formatting
{
    var full = TorrentMetadataParser.BuildMagnetLink(null, HashA, "[ANi] Test - 01 [1080p]");
    AssertEq(full, $"magnet:?xt=urn:btih:{HashA}&dn=%5BANi%5D%20Test%20-%2001%20%5B1080p%5D", "Full magnet");

    var compact = TorrentMetadataParser.BuildMagnetLink(full, null, null, compact: true);
    AssertEq(compact, $"magnet:?xt=urn:btih:{HashA}", "Compact magnet");

    var tracked = TorrentMetadataParser.BuildMagnetLink(full, null, "[ANi] Test - 01 [1080p]", includeTrackers: true);
    AssertTrue(tracked.Contains("&tr="), "Trackers appended");
    AssertEq(TorrentMetadataParser.ExtractInfoHash(tracked), HashA, "InfoHash extracted");
    Console.WriteLine("[PASS] Magnet compaction & trackers");
}

// 3. Mikan HTML, Cover URL normalization, RSS XML & Deduplication
{
    AssertEq(
        MikanParser.NormalizeCoverUrl("/images/Bangumi/202310/frieren.jpg?width=400&height=560&format=webp", "https://mikanani.me"),
        "https://mikanani.me/images/Bangumi/202310/frieren.jpg?width=400&height=560",
        "Strip format=webp");

    var searchHtml = $@"
      <ul><li>
        <a href=""/Home/Bangumi/3141""><span class=""b-lazy"" data-src=""/images/Bangumi/202310/frieren.jpg?format=webp""></span></a>
        <div class=""an-info""><a class=""an-text"" title=""葬送的芙莉莲"" href=""/Home/Bangumi/3141"">葬送的芙莉莲</a></div>
      </li></ul>
      <table>
        <tr class=""js-search-results-row"">
          <td>
            <a class=""magnet-link-wrap"" href=""/Home/Episode/{HashA}"">[LoliHouse] 葬送的芙莉莲 - 01 [1080p][简繁内封]</a>
            <a class=""js-magnet"" data-clipboard-text=""magnet:?xt=urn:btih:{HashA}&amp;dn=test"">复制</a>
          </td>
          <td>418.5 MB</td>
          <td>2026/07/15 21:30</td>
          <td><a href=""/Download/20260715/{HashA}.torrent"">下载</a></td>
        </tr>
        <tr class=""js-search-results-row"">
          <td><a class=""magnet-link-wrap"" href=""/Home/Episode/{HashB}"">[ANi] 葬送的芙莉莲 - 02 [1080p][繁中][MP4]</a></td>
          <td>390.2 MB</td>
          <td>2026/07/22 21:30</td>
        </tr>
      </table>";

    var parsed = MikanParser.ParseSearchHtml(searchHtml, "https://mikanani.me");
    AssertEq(parsed.Bangumis.Count, 1, "Bangumi count");
    AssertEq(parsed.Bangumis[0].CoverUrl, "https://mikanani.me/images/Bangumi/202310/frieren.jpg", "Bangumi CoverUrl");
    AssertEq(parsed.Items.Count, 2, "Search items count");
    AssertTrue(parsed.Items[1].Magnet.StartsWith($"magnet:?xt=urn:btih:{HashB}"), "Hash-derived magnet");

    var bangumiHtml = $@"
      <p class=""bangumi-title"">葬送的芙莉莲</p>
      <div class=""bangumi-poster"" style=""background-image: url('/images/Bangumi/202310/frieren.jpg?format=webp');""></div>
      <div class=""subgroup-text"" id=""370""><a href=""/Home/PublishGroup/222"">LoliHouse</a></div>
      <table><tr><td><a class=""magnet-link-wrap"" href=""/Home/Episode/{HashC}"">[LoliHouse] 葬送的芙莉莲 - 03 [1080p][简繁内封]</a></td><td>450 MB</td></tr></table>
      <a class=""js-expand-episode"">展开</a>";

    var bg = MikanParser.ParseBangumiHtml(bangumiHtml, "https://mikanani.me", "3141");
    AssertEq(bg.Title, "葬送的芙莉莲", "Bangumi title");
    AssertEq(bg.CoverUrl, "https://mikanani.me/images/Bangumi/202310/frieren.jpg", "Bangumi detail CoverUrl");
    AssertEq(bg.Subgroups.Count, 1, "Bangumi subgroups");
    AssertTrue(bg.Subgroups[0].HasExpand, "HasExpand");

    var rssXml = $@"<?xml version=""1.0"" encoding=""utf-8""?>
      <rss version=""2.0""><channel>
        <item>
          <title>[LoliHouse] 葬送的芙莉莲 - 01 [1080p][简繁内封]</title>
          <link>https://mikanani.me/Home/Episode/{HashA}</link>
          <torrent xmlns=""https://mikanani.me/0.1/""><contentLength>438829056</contentLength><pubDate>2026-07-15T21:31:11</pubDate></torrent>
          <enclosure type=""application/x-bittorrent"" length=""438829056"" url=""https://mikanani.me/Download/20260715/{HashA}.torrent""/>
        </item>
        <item>
          <title>[ANi] 葬送的芙莉莲 - 04 [1080p][简中][MP4]</title>
          <link>https://mikanani.me/Home/Episode/{HashD}</link>
          <enclosure type=""application/x-bittorrent"" length=""524288000"" url=""https://mikanani.me/Download/20260805/{HashD}.torrent""/>
        </item>
      </channel></rss>";

    var rssItems = MikanParser.ParseRssXml(rssXml, "https://mikanani.me");
    AssertEq(rssItems.Count, 2, "RSS count");
    var deduped = TorrentMetadataParser.DeduplicateAndEnrich(parsed.Items.Concat(rssItems));
    AssertEq(deduped.Count, 3, "Deduplicated total");

    // Seasonal season resolver + flat deduplicated poster parsing
    AssertEq(MikanParser.GetDefaultSeason(new DateTime(2026, 2, 10)), (2026, "冬"), "Season 冬");
    AssertEq(MikanParser.GetDefaultSeason(new DateTime(2026, 5, 10)), (2026, "春"), "Season 春");
    AssertEq(MikanParser.GetDefaultSeason(new DateTime(2026, 8, 10)), (2026, "夏"), "Season 夏");
    AssertEq(MikanParser.GetDefaultSeason(new DateTime(2026, 11, 28)), (2026, "秋"), "Season 秋");

    var seasonHtml = @"
      <ul>
        <li>
          <span data-src=""/images/Bangumi/202610/a.jpg?width=400&format=webp"" data-bangumiid=""4001""></span>
          <div class=""an-info""><div class=""date-text"">2026/11/28 更新</div><a href=""/Home/Bangumi/4001"" class=""an-text"" title=""番剧A &amp; 第一季"">番剧A &amp; 第一季</a></div>
        </li>
        <li>
          <span data-src=""/images/Bangumi/202610/a.jpg?width=400&format=webp"" data-bangumiid=""4001""></span>
          <div class=""an-info""><div class=""date-text"">2026/11/28 更新</div><a href=""/Home/Bangumi/4001"" class=""an-text"" title=""番剧A &amp; 第一季"">番剧A &amp; 第一季</a></div>
        </li>
        <li>
          <span data-src=""/images/Bangumi/202610/b.jpg?width=400&format=webp"" class=""greyout"" data-bangumiid=""4002""></span>
          <div class=""an-info""><div class=""date-text"">此番组下暂无作品</div></div>
        </li>
      </ul>";
    var seasonCards = MikanParser.ParseSeasonBangumisHtml(seasonHtml, "https://mikanani.me", "2026 秋");
    AssertEq(seasonCards.Count, 1, "Season cards deduplicated & excludes no-work entries");
    AssertEq(seasonCards[0].Title, "番剧A & 第一季", "Decoded season card title");
    AssertEq(seasonCards[0].UpdateText, "2026/11/28 更新", "Season card UpdateText");
    AssertEq(seasonCards[0].CoverUrl, "https://mikanani.me/images/Bangumi/202610/a.jpg?width=400", "Normalized season cover URL");
    Console.WriteLine("[PASS] MikanParser HTML/Cover/RSS & deduplication");
}

// 4. ConfigService roundtrip
{
    var tempDir = Path.Combine(Path.GetTempPath(), $"mikan-cfg-test-{Guid.NewGuid():N}");
    var cfgPath = Path.Combine(tempDir, "config.json");
    try
    {
        var svc = new ConfigService(cfgPath);
        var saved = svc.Save(new AppConfig
        {
            BaseUrl = "mikanime.tv/",
            ProxyMode = "custom",
            ProxyUrl = "127.0.0.1:7890",
            TimeoutSeconds = 20,
            Theme = "Light",
            SearchHistory = new List<string> { "芙莉莲" },
            WindowWidth = 1440,
            WindowHeight = 900,
            WindowLeft = 120,
            WindowTop = 80,
            WindowMaximized = true,
            RightPanelRatio = 0.345,
            PikPakExePath = @"C:\Program Files\PikPak\PikPak.exe",
            PikPakAutoConfirm = true,
            PikPakAutoDownloadToDevice = true,
            PikPakCleanupCloudAfterDownload = true,
            PikPakConfirmDelayMs = 1500,
            PikPakCloudWaitSeconds = 8,
            FavoriteBangumis = new List<FavoriteBangumi>
            {
                new() { Id = "3141", Title = "葬送的芙莉莲", CoverUrl = "https://mikanani.me/images/frieren.jpg", UpdateText = "2026/11/28 更新", WatchStatus = "watched" },
                new() { Id = "3141", Title = "Duplicate should drop" },
                new() { Id = "4001", Title = "番剧A", WatchStatus = "" }
            }
        });
        AssertEq(saved.BaseUrl, "https://mikanime.tv", "Normalized BaseUrl");
        AssertEq(saved.ProxyUrl, "http://127.0.0.1:7890", "Normalized ProxyUrl");
        var reloaded = svc.Load();
        AssertEq(reloaded.Theme, "Light", "Reloaded Theme");
        AssertEq(reloaded.SearchHistory.Count, 1, "Reloaded History");
        AssertEq(reloaded.WindowWidth, 1440.0, "Reloaded WindowWidth");
        AssertEq(reloaded.WindowHeight, 900.0, "Reloaded WindowHeight");
        AssertEq(reloaded.WindowLeft, 120.0, "Reloaded WindowLeft");
        AssertEq(reloaded.WindowTop, 80.0, "Reloaded WindowTop");
        AssertEq(reloaded.WindowMaximized, true, "Reloaded WindowMaximized");
        AssertEq(reloaded.RightPanelRatio, 0.345, "Reloaded RightPanelRatio");
        AssertEq(reloaded.PikPakExePath, @"C:\Program Files\PikPak\PikPak.exe", "Reloaded PikPakExePath");
        AssertEq(reloaded.PikPakAutoConfirm, true, "Reloaded PikPakAutoConfirm");
        AssertEq(reloaded.PikPakAutoDownloadToDevice, true, "Reloaded PikPakAutoDownloadToDevice");
        AssertEq(reloaded.PikPakCleanupCloudAfterDownload, true, "Reloaded PikPakCleanupCloudAfterDownload");
        AssertEq(reloaded.PikPakConfirmDelayMs, 1500, "Reloaded PikPakConfirmDelayMs");
        AssertEq(reloaded.PikPakCloudWaitSeconds, 8, "Reloaded PikPakCloudWaitSeconds");
        AssertEq(reloaded.FavoriteBangumis.Count, 2, "FavoriteBangumis deduplicated count");
        AssertEq(reloaded.FavoriteBangumis[0].Id, "3141", "First favorite Id");
        AssertEq(reloaded.FavoriteBangumis[0].Title, "葬送的芙莉莲", "First favorite Title");
        AssertEq(reloaded.FavoriteBangumis[0].WatchStatus, "watched", "First favorite WatchStatus roundtrip");
        AssertEq(reloaded.FavoriteBangumis[1].WatchStatus, "watching", "Legacy empty WatchStatus defaults to watching");

        // Regression test: mutating cloned config (like SettingsWindow) must preserve FavoriteBangumis across save/reload
        var clonedAfterSettings = reloaded.Clone();
        clonedAfterSettings.TimeoutSeconds = 30;
        clonedAfterSettings.PikPakCleanupCloudAfterDownload = false;
        svc.Save(clonedAfterSettings);
        var reloadedAfterSettings = svc.Load();
        AssertEq(reloadedAfterSettings.FavoriteBangumis.Count, 2, "FavoriteBangumis preserved after cloned config save");
        AssertEq(reloadedAfterSettings.FavoriteBangumis[0].Id, "3141", "First favorite Id preserved");
        AssertEq(reloadedAfterSettings.PikPakCloudFolderName, "番剧下载", "Default PikPakCloudFolderName preserved");

        AssertEq(PikPakService.NormalizeCloudFolderName(" /番剧下载/ "), "番剧下载", "NormalizeCloudFolderName trims slashes and whitespace");
        AssertEq(PikPakService.NormalizeCloudFolderName("   "), "", "NormalizeCloudFolderName preserves intentional blank");
        var customFolderCfg = reloadedAfterSettings.Clone();
        customFolderCfg.PikPakCloudFolderName = " /动画归档\\ ";
        svc.Save(customFolderCfg);
        var reloadedCustomFolder = svc.Load();
        AssertEq(reloadedCustomFolder.PikPakCloudFolderName, "动画归档", "Custom PikPakCloudFolderName roundtrip normalized");

        // Regression tests for IsFolderAlreadySelectedOnSaveRow (never match background breadcrumb behind modal)
        var modifyBtnRect = new System.Windows.Rect(540, 420, 44, 24);
        AssertTrue(
            !PikPakService.IsFolderAlreadySelectedOnSaveRow(
                modifyBtnRect,
                new[]
                {
                    ("番剧下载", new System.Windows.Rect(280, 148, 80, 26)),
                    ("默认文件夹", new System.Windows.Rect(420, 421, 90, 22)),
                },
                "番剧下载",
                1.0),
            "Background breadcrumb + 默认文件夹 must NOT skip modify step");
        AssertTrue(
            !PikPakService.IsFolderAlreadySelectedOnSaveRow(
                modifyBtnRect,
                new[]
                {
                    ("番剧下载", new System.Windows.Rect(280, 148, 80, 26)),
                },
                "番剧下载",
                1.0),
            "Background breadcrumb alone without target on save row returns false");
        AssertTrue(
            PikPakService.IsFolderAlreadySelectedOnSaveRow(
                modifyBtnRect,
                new[]
                {
                    ("番剧下载", new System.Windows.Rect(420, 421, 80, 22)),
                },
                "番剧下载",
                1.0),
            "Target folder directly left of 修改 returns true");
        AssertTrue(
            PikPakService.IsFolderAlreadySelectedOnSaveRow(
                modifyBtnRect,
                new[]
                {
                    ("全部文件/番剧下载", new System.Windows.Rect(360, 421, 140, 22)),
                },
                "番剧下载",
                1.0),
            "Full path ending with target folder left of 修改 returns true");
        AssertTrue(
            !PikPakService.IsFolderAlreadySelectedOnSaveRow(
                modifyBtnRect,
                new[]
                {
                    ("默认文件夹", new System.Windows.Rect(380, 421, 80, 22)),
                    ("番剧下载", new System.Windows.Rect(470, 421, 60, 22)),
                },
                "番剧下载",
                1.0),
            "默认文件夹 on save row always rejects fast-path skip");
        AssertTrue(
            !PikPakService.IsFolderAlreadySelectedOnSaveRow(
                modifyBtnRect,
                new[]
                {
                    ("番剧下载", new System.Windows.Rect(610, 421, 80, 22)),
                },
                "番剧下载",
                1.0),
            "Target label to the right of 修改 returns false");

        AssertEq(
            PikPakService.ExtractExePathFromCommand("\"C:\\Program Files\\PikPak\\PikPak.exe\" \"%1\" -StartType:torrent"),
            @"C:\Program Files\PikPak\PikPak.exe",
            "Quoted registry exe path");

        // ResolveDataDirectory must preserve writable portable dirs and redirect Program Files to LocalAppData
        AssertEq(
            Path.GetFullPath(ConfigService.ResolveDataDirectory(tempDir)).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(tempDir).TrimEnd(Path.DirectorySeparatorChar),
            "ResolveDataDirectory keeps writable portable directory");
        var progFilesInstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "蜜柑磁链助手");
        var resolvedInstalledDir = ConfigService.ResolveDataDirectory(progFilesInstallDir);
        var expectedLocalDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MikanMagnetStudio");
        AssertEq(
            Path.GetFullPath(resolvedInstalledDir).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(expectedLocalDir).TrimEnd(Path.DirectorySeparatorChar),
            "ResolveDataDirectory redirects ProgramFiles install to LocalApplicationData");
        AssertEq(
            PikPakService.ExtractExePathFromCommand(@"C:\Apps\PikPak.exe %1"),
            @"C:\Apps\PikPak.exe",
            "Unquoted registry exe path");

        // Test matching truncated PikPak My Pack item titles against Mikan task titles
        var sampleTask = new DownloadTaskItem
        {
            Title = "[CheeseAni] Kanteishi Kari [1-12][CR-WebRip 1080p HEVC AAC ASS][简繁内封]",
            EpisodeDisplay = "01-12"
        };
        AssertTrue(PikPakService.MatchesPikPakItemName("[CheeseAni] Kanteishi Kari [1-12][CR-WebRip ...", sampleTask), "Matches truncated batch label");
        var ep12Task = new DownloadTaskItem
        {
            Title = "[LoliHouse] /7th Time Loop - 12 [WebRip 1080p]",
            EpisodeDisplay = "EP 12"
        };
        AssertTrue(PikPakService.MatchesPikPakItemName("[LoliHouse] /7th Time Loop - 12 [We...", ep12Task), "Matches exact episode 12");
        AssertTrue(!PikPakService.MatchesPikPakItemName("[LoliHouse] /7th Time Loop - 11 [We...", ep12Task), "Does not false-match episode 11");

        // Ensure resilient clipboard helper never throws even if clipboard is locked/unavailable in sandbox
        _ = PikPakService.TrySetClipboardText("magnet:?xt=urn:btih:test", out _, maxAttempts: 2, delayMs: 5);

        // Test PikPak primary-blue button visual detection (with white text gap + dimmed/disabled distractors)
        const int w = 800, h = 600;
        var bgra = new byte[w * h * 4];
        void FillRect(int rx, int ry, int rw, int rh, byte r, byte g, byte b)
        {
            for (var py = ry; py < ry + rh; py++)
            {
                for (var px = rx; px < rx + rw; px++)
                {
                    var off = (py * w + px) * 4;
                    bgra[off] = b;
                    bgra[off + 1] = g;
                    bgra[off + 2] = r;
                    bgra[off + 3] = 255;
                }
            }
        }
        // Dark dimmed sidebar blue button (behind modal backdrop) -> ignored
        FillRect(20, 80, 140, 38, 24, 55, 127);
        // Disabled pale-blue submit button -> ignored
        FillRect(300, 260, 180, 40, 165, 195, 255);
        // Enabled PikPak primary-blue button (#306EFF) with white text stripes in middle
        FillRect(320, 410, 180, 40, 48, 110, 255);
        for (var py = 424; py <= 436; py++)
        {
            for (var px = 370; px <= 450; px += 3)
            {
                var off = (py * w + px) * 4;
                bgra[off] = 255;
                bgra[off + 1] = 255;
                bgra[off + 2] = 255;
            }
        }

        var blueHit = PikPakService.FindPikPakBlueButtonInBgra(bgra, w, h, 190, 110, w - 4, h - 4, 1.0, preferLowest: true);
        AssertTrue(blueHit.HasValue, "FindPikPakBlueButtonInBgra finds active #306EFF button");
        AssertTrue(Math.Abs(blueHit!.Value.CenterX - 410) <= 4, $"Blue button CenterX near 410 (got {blueHit.Value.CenterX})");
        AssertTrue(Math.Abs(blueHit.Value.CenterY - 430) <= 4, $"Blue button CenterY near 430 (got {blueHit.Value.CenterY})");

        // Test recent timestamp detection for My Pack / Recent newly saved items
        var now = new DateTime(2026, 11, 28, 16, 36, 0);
        AssertTrue(PikPakService.IsRecentTimestampText("刚刚", now), "Recent label: 刚刚");
        AssertTrue(PikPakService.IsRecentTimestampText("3分钟前", now), "Recent label: 3分钟前");
        AssertTrue(PikPakService.IsRecentTimestampText("3.8 GB  2026-11-28 16:34", now), "Recent timestamp within 2 mins");
        AssertTrue(!PikPakService.IsRecentTimestampText("215.89 MB  2026-10-27 10:22", now), "Old timestamp rejected");

        // Test background compact magnet payload builder
        var bgPayload = PikPakService.BuildBackgroundMagnetPayload(new[]
        {
            new DownloadTaskItem { InfoHash = HashA, Magnet = $"magnet:?xt=urn:btih:{HashA}&dn=TestA" },
            new DownloadTaskItem { Magnet = $"magnet:?xt=urn:btih:{HashB}&dn=TestB" }
        });
        AssertEq(bgPayload, $"magnet:?xt=urn:btih:{HashA}\nmagnet:?xt=urn:btih:{HashB}", "BuildBackgroundMagnetPayload compact pure-ASCII lines");

        // Test forbidden-label guard (prevents selecting My Pack / selection toolbars / size labels)
        AssertTrue(PikPakService.IsForbiddenDownloadLabel("My Pack"), "Blocks My Pack folder");
        AssertTrue(PikPakService.IsForbiddenDownloadLabel("已选 1 项"), "Blocks selection toolbar");
        AssertTrue(PikPakService.IsForbiddenDownloadLabel("下载到设备"), "Blocks action label");
        AssertTrue(PikPakService.IsForbiddenDownloadLabel("3.8 GB"), "Blocks file size label");
        AssertTrue(!PikPakService.IsForbiddenDownloadLabel("[CheeseAni] Kanteishi Kari [1-12][CR-WebRip ..."), "Allows actual anime file label");

        // Strict submission-timestamp isolation tests
        var submitDt = new DateTime(2026, 11, 28, 20, 1, 15);
        var evalNow = new DateTime(2026, 11, 28, 20, 1, 40);
        AssertTrue(PikPakService.IsSavedAtOrAfter("3.8 GB  2026-11-28 20:01", submitDt, evalNow), "Allows item saved at submit minute");
        AssertTrue(!PikPakService.IsSavedAtOrAfter("3.8 GB  2026-11-28 20:00", submitDt, evalNow), "Blocks item saved 1 min BEFORE submit");
        AssertTrue(PikPakService.IsSavedAtOrAfter("刚刚", submitDt, evalNow), "Allows 刚刚");
        AssertTrue(!PikPakService.IsSavedAtOrAfter("2分钟前", submitDt, evalNow), "Blocks 2分钟前 when elapsed is 25s");
        AssertTrue(PikPakService.IsSavedAtOrAfter("1小时前", submitDt, submitDt.AddMinutes(65)), "Allows 1小时前 after 65 min download");
        AssertTrue(!PikPakService.IsSavedAtOrAfter("2小时前", submitDt, submitDt.AddMinutes(20)), "Blocks 2小时前 after 20 min elapsed");
        AssertTrue(!PikPakService.IsSavedAtOrAfter("2026-10-27 10:22", submitDt, evalNow), "Blocks old item");

        // Context-menu download label guard tests (never click modal checkboxes like 无需确认直接下载)
        AssertTrue(PikPakService.IsValidContextDownloadMenuLabel("下载到设备"), "Allows 下载到设备");
        AssertTrue(PikPakService.IsValidContextDownloadMenuLabel("下载"), "Allows 下载");
        AssertTrue(!PikPakService.IsValidContextDownloadMenuLabel("无需确认直接下载"), "Blocks 无需确认直接下载 checkbox");
        AssertTrue(!PikPakService.IsValidContextDownloadMenuLabel("PC 上的下载"), "Blocks PC 上的下载 sidebar");
        AssertTrue(!PikPakService.IsValidContextDownloadMenuLabel("云下载"), "Blocks 云下载");

        // Context-menu trash/delete label guard tests (never permanent-delete)
        AssertTrue(PikPakService.IsValidContextDeleteMenuLabel("移入回收站"), "Allows 移入回收站");
        AssertTrue(PikPakService.IsValidContextDeleteMenuLabel("删除"), "Allows 删除");
        AssertTrue(PikPakService.IsValidContextDeleteMenuLabel("Move to trash"), "Allows Move to trash");
        AssertTrue(!PikPakService.IsValidContextDeleteMenuLabel("彻底删除"), "Blocks 彻底删除");
        AssertTrue(!PikPakService.IsValidContextDeleteMenuLabel("永久删除"), "Blocks 永久删除");
        AssertTrue(!PikPakService.IsValidContextDeleteMenuLabel("清空回收站"), "Blocks 清空回收站");
        AssertTrue(!PikPakService.IsValidContextDeleteMenuLabel("取消"), "Blocks 取消");

        // PikPak PC device download queue state evaluation tests
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "PC 上的下载", "下载中", "已完成", "全部暂停", "暂无下载任务" }).State,
            "idle",
            "Idle when only chrome + empty message");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "下载中 (0)", "已完成 (8)" }).State,
            "idle",
            "Idle when active count badge is zero");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "下载中 (2)", "Episode01.mp4", "12.5 MB/s", "45%" }).State,
            "active",
            "Active when speed/percentage present");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "Episode02.mkv", "等待下载" }).State,
            "active",
            "Active when queued");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "Episode03.mkv", "已暂停" }).State,
            "paused",
            "Paused when item paused");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "Episode04.mkv", "下载失败" }).State,
            "failed",
            "Failed when item failed");

        // Regression tests for crowded / expanded batch rows (must NEVER misclassify as idle and delete early!)
        var crowdedTexts = new List<string> { "PC 上的下载", "下载中", "已完成" };
        for (var ep = 1; ep <= 12; ep++)
        {
            crowdedTexts.Add($"[LoliHouse] Nozomanu Fushi no Boukensha - {ep:00} [WebRip 1080p].mkv");
        }
        for (var k = 0; k < 119; k++)
        {
            crowdedTexts.Add($"row_attr_{k}");
        }
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(crowdedTexts).State,
            "active",
            "134-text batch queue with .mkv rows stays active without speed/%");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "下载中", "12.5 MB / 450.2 MB" }).State,
            "active",
            "Size progress ratio stays active");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "下载中", "1 / 12" }).State,
            "active",
            "File count progress ratio stays active");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "下载中 12", "已完成 0" }).State,
            "active",
            "Space-separated active badge stays active");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "下载中", "等待中" }).State,
            "active",
            "Waiting state stays active");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "下载中", "解析中" }).State,
            "active",
            "Parsing state stays active");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(Array.Empty<string>()).State,
            "wrong_view",
            "Empty UIA list reports wrong_view");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "全部文件", "番剧下载", "[LoliHouse] Nozomanu [01-12]" }).State,
            "wrong_view",
            "Non-downloads view reports wrong_view");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "PC 上的下载", "下载中", "已完成", "清空记录", "OldAnime01.mkv" }).State,
            "wrong_view",
            "Completed tab reports wrong_view");
        var unrecognized25 = Enumerable.Range(1, 25).Select(i => $"misc_{i}").Concat(new[] { "PC 上的下载", "下载中" }).ToArray();
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(unrecognized25).State,
            "uncertain",
            "Crowded unrecognized downloads view reports uncertain rather than idle");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "PC 上的下载", "下载中", "已完成", "全部暂停", "全部开始", "最大并行: 5", "暂无下载中的任务" }).State,
            "idle",
            "Idle when real PikPak empty notice '暂无下载中的任务' is shown");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "PC 上的下载", "下载中", "PikPak 云盘", "帮助中心", "兑换码", "avatar", "我的分享", "播放历史", "已加星标", "引荐奖励计划 activity", "暂无下载中的任务" }).State,
            "idle",
            "Idle when left-sidebar chrome labels appear alongside '暂无下载中的任务'");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "PC 上的下载", "下载中", "已完成", "暂无下载中的任务", "1", "0", "265" }).State,
            "idle",
            "Idle when standalone numeric badge counters appear alongside '暂无下载中的任务'");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "PC 上的下载", "下载中", "已完成", "暂无下载中的任务", "99+" }).State,
            "idle",
            "Idle when standalone numeric-plus badge appears alongside '暂无下载中的任务'");
        AssertEq(
            PikPakService.EvaluateDeviceDownloadQueueState(new[] { "PC 上的下载", "下载中 1", "32.9 MB/s", "高速下载中...", "最大并行: 5", "[LoliHouse] Nozomanu [01-12]", "0 / 12" }).State,
            "active",
            "Active when real PikPak batch download row is shown");

        // Batch / collection detection & file-vs-folder classification tests
        AssertTrue(
            PikPakService.IsBatchCollectionTask(new MikanMagnetApp.Models.DownloadTaskItem
            {
                Title = "[LoliHouse] Nozomanu Fushi no Boukensha [01-12][WebRip 1080p HEVC-10bit AAC]",
                EpisodeDisplay = "01-12"
            }),
            "Detects [01-12] batch with EpisodeDisplay");
        AssertTrue(
            PikPakService.IsBatchCollectionTask(new MikanMagnetApp.Models.DownloadTaskItem
            {
                Title = "[LoliHouse] Nozomanu Fushi no Boukensha [01-12][WebRip 1080p HEVC-10bit AAC]",
                EpisodeDisplay = ""
            }),
            "Detects [01-12] batch from title even when EpisodeDisplay is empty");
        AssertTrue(
            PikPakService.IsBatchCollectionTask(new MikanMagnetApp.Models.DownloadTaskItem
            {
                Title = "某番剧 全12集 合集 1080p",
                EpisodeDisplay = ""
            }),
            "Detects Chinese collection keywords");
        AssertTrue(
            !PikPakService.IsBatchCollectionTask(new MikanMagnetApp.Models.DownloadTaskItem
            {
                Title = "[LoliHouse] Nozomanu Fushi no Boukensha - 05 [WebRip 1080p]",
                EpisodeDisplay = "EP 05"
            }),
            "Single EP task is not classified as batch");
        AssertTrue(
            !PikPakService.LooksLikeMediaOrSubtitleFileName("[LoliHouse] Nozomanu Fushi no Boukensha [01-12][WebRip 1080p HEVC-10bit AAC]"),
            "Collection folder name is not a media filename");
        AssertTrue(
            PikPakService.LooksLikeMediaOrSubtitleFileName("[LoliHouse] Nozomanu Fushi no Boukensha - 01 [WebRip 1080p].mkv"),
            "Episode .mkv file is recognized as media filename");

        // Download confirmation modal guard tests (never blindly click arbitrary blue buttons)
        AssertTrue(
            PikPakService.IsDownloadConfirmModalOpen(new[] { "下载到设备", "保存到", "D:\\Downloads", "无需确认直接下载", "取消", "下载" }),
            "Recognizes real download-to-device confirmation modal");
        AssertTrue(
            !PikPakService.IsDownloadConfirmModalOpen(new[] { "最近保存", "[LoliHouse] EP01.mkv", "Premium" }),
            "Does not misclassify file list as download confirmation modal");
        AssertTrue(
            !PikPakService.IsDownloadConfirmModalOpen(new[] { "下载到设备", "重命名", "删除" }),
            "Does not misclassify right-click context menu as download confirmation modal");
        AssertTrue(
            !PikPakService.IsDownloadConfirmModalOpen(new[] { "删除文件吗？", "15天内可在回收站中找回文件", "取消", "删除" }),
            "Does not misclassify trash modal as download confirmation modal");

        AssertTrue(PikPakService.IsValidContextDeleteMenuLabel("删除 [Delete]"), "Allows 删除 [Delete]");

        // Modal dialog classification safety tests (must distinguish Trash vs Rename vs Permanent Delete)
        AssertEq(
            PikPakService.ClassifyModalDialog(new[] { "删除文件吗？", "15天内可在回收站中找回文件", "取消", "删除" }),
            "trash",
            "Classifies TrashFiles confirmation dialog");
        AssertEq(
            PikPakService.ClassifyModalDialog(new[] { "重命名", "取消", "确定" }),
            "rename",
            "Classifies RenameFile dialog");
        AssertEq(
            PikPakService.ClassifyModalDialog(new[] { "永久删除", "删除后无法恢复", "取消" }),
            "permanent_delete",
            "Classifies permanent delete dialog");
        AssertEq(
            PikPakService.ClassifyModalDialog(new[] { "最近保存", "[UHA-WINGS] EP01.mkv" }),
            "none",
            "Returns none when no modal dialog is visible");
        AssertTrue(!PikPakService.IsValidContextDeleteMenuLabel("删除文件吗？"), "Blocks TrashFiles modal title");
        AssertTrue(!PikPakService.IsValidContextDeleteMenuLabel("删除中…"), "Blocks deleting toast");
        AssertEq(
            PikPakService.ClassifyModalDialog(new[] { "下载到设备", "重命名", "删除" }),
            "none",
            "Context menu containing 重命名 must not trigger rename dialog");

        // Test sticky right-panel vertical centering offset math
        AssertEq(MikanMagnetApp.MainWindow.ComputeStickyVerticalOffset(288, 3000, 900, 700), 0.0, "Sticky top clamped at 0");
        AssertEq(MikanMagnetApp.MainWindow.ComputeStickyVerticalOffset(-212, 3000, 900, 700), 312.0, "Sticky centered mid-scroll");
        AssertEq(MikanMagnetApp.MainWindow.ComputeStickyVerticalOffset(-2400, 3000, 900, 700), 2300.0, "Sticky bottom clamped to workspace");
        AssertEq(MikanMagnetApp.MainWindow.ComputeStickyVerticalOffset(-50, 700, 900, 700), 0.0, "Sticky when workspace equals panel height");

        // Data backup export & restore tests (full restore + cross-PC PikPak adaptation + merge mode + raw config compatibility)
        var backupFilePath = Path.Combine(tempDir, "exported-backup.json");
        var sourceConfig = new AppConfig
        {
            BaseUrl = "https://mikanime.tv",
            ProxyMode = "custom",
            ProxyUrl = "http://127.0.0.1:7897",
            TimeoutSeconds = 25,
            Theme = "Dark",
            SearchHistory = new List<string> { "芙莉莲", "药屋少女", "芙莉莲" },
            PikPakExePath = @"Z:\OldMachine\PikPak\PikPak.exe",
            PikPakCloudFolderName = "动画收藏",
            PikPakAutoConfirm = false,
            PikPakAutoDownloadToDevice = true,
            PikPakCleanupCloudAfterDownload = true,
            PikPakConfirmDelayMs = 2200,
            PikPakCloudWaitSeconds = 12,
            WindowWidth = 1400,
            WindowHeight = 900,
            WindowLeft = 20,
            WindowTop = 30,
            FavoriteBangumis = new List<FavoriteBangumi>
            {
                new() { Id = "4092", Title = "冷淡的佐藤同学只对我撒娇", WatchStatus = "watching" },
                new() { Id = "3743", Title = "朋友的妹妹只喜欢烦我", WatchStatus = "watched" }
            }
        };
        var exportedPkg = svc.ExportBackup(backupFilePath, sourceConfig);
        AssertEq(exportedPkg.Format, AppBackupPackage.FormatId, "Backup FormatId matches");
        AssertEq(exportedPkg.SchemaVersion, AppBackupPackage.CurrentSchemaVersion, "Backup SchemaVersion matches");
        AssertTrue(File.Exists(backupFilePath), "Exported backup JSON file exists");
        var rawBackupJson = File.ReadAllText(backupFilePath, Encoding.UTF8);
        AssertTrue(rawBackupJson.Contains("冷淡的佐藤同学只对我撒娇", StringComparison.Ordinal), "Exported JSON keeps readable Chinese text");

        var readPkg = ConfigService.ReadBackupFile(backupFilePath);
        AssertEq(readPkg.Data.BaseUrl, "https://mikanime.tv", "ReadBackupFile restores BaseUrl");
        AssertEq(readPkg.Data.Theme, "Dark", "ReadBackupFile restores Theme");
        AssertEq(readPkg.Data.PikPakCloudFolderName, "动画收藏", "ReadBackupFile restores PikPakCloudFolderName");
        AssertEq(readPkg.Data.FavoriteBangumis.Count, 2, "ReadBackupFile restores 2 favorite bangumis");
        AssertEq(readPkg.Data.FavoriteBangumis[1].WatchStatus, "watched", "ReadBackupFile preserves WatchStatus");
        AssertEq(readPkg.Data.SearchHistory.Count, 2, "ReadBackupFile deduplicates SearchHistory");

        var currentPcConfig = new AppConfig
        {
            BaseUrl = "https://mikanani.me",
            Theme = "Light",
            PikPakCloudFolderName = "番剧下载",
            WindowWidth = 1720,
            WindowHeight = 1040,
            WindowLeft = 120,
            WindowTop = 55,
            SearchHistory = new List<string> { "药屋少女", "间谍过家家" },
            FavoriteBangumis = new List<FavoriteBangumi>
            {
                new() { Id = "3743", Title = "朋友的妹妹只喜欢烦我", WatchStatus = "watching" },
                new() { Id = "9999", Title = "本地已有番剧", WatchStatus = "wish" }
            }
        };

        // Full overwrite restore adapts missing PikPak path & preserves live window bounds
        var fullRestore = svc.RestoreFromBackup(
            readPkg,
            currentPcConfig,
            mergeOnly: false,
            detectPikPakExe: () => @"C:\NewPC\PikPak\PikPak.exe",
            fileExists: _ => false);
        AssertEq(fullRestore.RestoredConfig.BaseUrl, "https://mikanime.tv", "Full restore updates BaseUrl");
        AssertEq(fullRestore.RestoredConfig.Theme, "Dark", "Full restore updates Theme");
        AssertEq(fullRestore.RestoredConfig.PikPakExePath, @"C:\NewPC\PikPak\PikPak.exe", "Full restore auto-adapts missing PikPak path on new PC");
        AssertTrue(fullRestore.PikPakPathAutoAdjusted, "Full restore flags PikPakPathAutoAdjusted");
        AssertEq(fullRestore.RestoredConfig.WindowLeft, 120.0, "Full restore preserves current PC WindowLeft");
        AssertEq(fullRestore.RestoredConfig.WindowWidth, 1720.0, "Full restore preserves current PC WindowWidth");
        AssertTrue(!string.IsNullOrEmpty(fullRestore.SafetyBackupPath) && File.Exists(fullRestore.SafetyBackupPath), "Full restore creates pre-restore safety snapshot");

        // Full overwrite restore clears missing PikPak path to empty when none detected locally
        var fullRestoreNoExe = svc.RestoreFromBackup(
            readPkg,
            currentPcConfig,
            mergeOnly: false,
            detectPikPakExe: () => "",
            fileExists: _ => false);
        AssertEq(fullRestoreNoExe.RestoredConfig.PikPakExePath, "", "Full restore resets missing PikPak path to auto-detect when absent locally");

        // Merge-only restore keeps current settings while deduplicating and adding new favorites + search history
        var mergeRestore = svc.RestoreFromBackup(readPkg, currentPcConfig, mergeOnly: true);
        AssertEq(mergeRestore.RestoredConfig.BaseUrl, "https://mikanani.me", "Merge restore keeps current BaseUrl");
        AssertEq(mergeRestore.RestoredConfig.Theme, "Light", "Merge restore keeps current Theme");
        AssertEq(mergeRestore.RestoredConfig.PikPakCloudFolderName, "番剧下载", "Merge restore keeps current PikPak folder");
        AssertEq(mergeRestore.AppliedFavorites, 1, "Merge restore adds 1 new favorite without duplicating existing 3743");
        AssertEq(mergeRestore.RestoredConfig.FavoriteBangumis.Count, 3, "Merge restore totals 3 favorites");
        AssertEq(mergeRestore.AppliedHistory, 1, "Merge restore adds 1 new search term without duplicating 药屋少女");
        AssertEq(mergeRestore.RestoredConfig.SearchHistory.Count, 3, "Merge restore totals 3 search history items");

        // Raw config.json compatibility & invalid file rejection
        var rawCfgCompat = ConfigService.ReadBackupFile(cfgPath);
        AssertTrue(rawCfgCompat.Data.FavoriteBangumis.Count >= 0 && rawCfgCompat.Format == "RawConfig", "ReadBackupFile supports raw config.json directly");
        var badJsonPath = Path.Combine(tempDir, "broken.json");
        File.WriteAllText(badJsonPath, "{ invalid json");
        AssertThrows<ArgumentException>(() => ConfigService.ReadBackupFile(badJsonPath), "Rejects malformed JSON");
        var unrelatedJsonPath = Path.Combine(tempDir, "unrelated.json");
        File.WriteAllText(unrelatedJsonPath, "{\"hello\":\"world\"}");
        AssertThrows<ArgumentException>(() => ConfigService.ReadBackupFile(unrelatedJsonPath), "Rejects unrelated JSON object");
    }
    finally
    {
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }
    Console.WriteLine("[PASS] ConfigService persistence & validation");
}

// 5. Validate all Alibaba Iconfont StreamGeometry paths + Zero-Emoji Audit
{
    var desktopDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    var iconsFile = Path.Combine(desktopDir, "Resources", "Icons.xaml");
    AssertTrue(File.Exists(iconsFile), $"Icons.xaml exists at {iconsFile}");

    var doc = XDocument.Load(iconsFile);
    XNamespace wpfx = "http://schemas.microsoft.com/winfx/2006/xaml";
    var geomCount = 0;
    foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "StreamGeometry"))
    {
        var key = el.Attribute(wpfx + "Key")?.Value ?? "(unnamed)";
        var pathData = el.Value.Trim();
        var parsed = Geometry.Parse(pathData);
        AssertTrue(parsed != null, $"Geometry.Parse({key})");
        geomCount++;
    }
    AssertTrue(geomCount >= 18, $"At least 18 icon geometries validated (got {geomCount})");

    // Zero-emoji audit across all .xaml and .cs files in desktop/
    var sourceFiles = Directory.GetFiles(desktopDir, "*.*", SearchOption.AllDirectories)
        .Where(f => (f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                    && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));

    foreach (var file in sourceFiles)
    {
        var text = File.ReadAllText(file, Encoding.UTF8);
        foreach (var rune in text.EnumerateRunes())
        {
            var cp = rune.Value;
            var isEmojiOrDingbat =
                (cp >= 0x1F000 && cp <= 0x1FAFF) ||
                (cp >= 0x2600 && cp <= 0x27BF) ||
                cp == 0xFE0F ||
                cp == 0x200D;
            if (isEmojiOrDingbat)
            {
                throw new Exception($"Emoji/Symbol U+{cp:X4} found in {file}");
            }
        }
    }
    Console.WriteLine($"[PASS] Validated {geomCount} Iconfont vector geometries & zero-emoji audit");

    // 6. Validate LightTheme & DarkTheme selected-row zebra stripes and input field contrast brushes
    string[] requiredThemeKeys =
    {
        "RowSelectedEvenBrush", "RowSelectedOddBrush",
        "RowSelectedEvenBorderBrush", "RowSelectedOddBorderBrush",
        "InputBgBrush", "InputFocusBgBrush",
        "InputBorderBrush", "InputHoverBorderBrush", "InputTopShadeBrush",
        "NavPressPillBrush",
        "StatsCardBgBrush", "BentoSoftCardBgBrush", "BentoNeutralBgBrush"
    };
    foreach (var themeFileName in new[] { "LightTheme.xaml", "DarkTheme.xaml" })
    {
        var themePath = Path.Combine(desktopDir, "Resources", themeFileName);
        AssertTrue(File.Exists(themePath), $"{themeFileName} exists");
        var themeDoc = XDocument.Load(themePath);
        var colorMap = themeDoc.Descendants()
            .Where(e => e.Name.LocalName == "SolidColorBrush")
            .ToDictionary(
                e => e.Attribute(wpfx + "Key")?.Value ?? "",
                e => e.Attribute("Color")?.Value ?? "");

        foreach (var reqKey in requiredThemeKeys)
        {
            AssertTrue(colorMap.ContainsKey(reqKey) && !string.IsNullOrWhiteSpace(colorMap[reqKey]),
                $"{themeFileName} defines {reqKey}");
        }

        AssertTrue(!string.Equals(colorMap["RowSelectedEvenBrush"], colorMap["RowSelectedOddBrush"], StringComparison.OrdinalIgnoreCase),
            $"{themeFileName} selected even/odd row colors differ");
        AssertTrue(!string.Equals(colorMap["InputBgBrush"], colorMap["BgSoftBrush"], StringComparison.OrdinalIgnoreCase),
            $"{themeFileName} InputBgBrush differs from BgSoftBrush");
        AssertTrue(!string.Equals(colorMap["InputBorderBrush"], colorMap["BorderBrushTheme"], StringComparison.OrdinalIgnoreCase),
            $"{themeFileName} InputBorderBrush differs from BorderBrushTheme");
        AssertTrue(!string.Equals(colorMap["BentoNeutralBgBrush"], colorMap["BgBrush"], StringComparison.OrdinalIgnoreCase),
            $"{themeFileName} BentoNeutralBgBrush differs from BgBrush");
    }
    Console.WriteLine("[PASS] LightTheme & DarkTheme selected-row stripes & input contrast brushes");
}

// 7. PikPak window candidate scoring & safe startup dismiss label tests
{
    var mainScore = PikPakService.ScorePikPakWindowCandidate("Chrome_WidgetWin_1", "PikPak", 1400, 900, hasVisibleRenderWidget: true);
    var helperScore = PikPakService.ScorePikPakWindowCandidate("Chrome_WidgetWin_1", "", 600, 500, hasVisibleRenderWidget: false);
    var otherOverlayScore = PikPakService.ScorePikPakWindowCandidate("Static", "PikPak Helper", 500, 400, hasVisibleRenderWidget: true);
    var hiddenRwScore = PikPakService.ScorePikPakWindowCandidate("Chrome_WidgetWin_1", "PikPak", 1400, 900, hasVisibleRenderWidget: false);
    AssertTrue(mainScore > helperScore, "PikPak main window beats untitled helper");
    AssertTrue(mainScore > otherOverlayScore, "Chrome_WidgetWin_1 PikPak beats non-Chrome window");
    AssertTrue(mainScore > hiddenRwScore, "Visible render widget window beats hidden render widget");

    foreach (var okLabel in new[] { "我知道了", "以后再说", "跳过", "Got it", "Skip" })
    {
        AssertTrue(PikPakService.IsSafeStartupDismissLabel(okLabel), $"Safe startup dismiss label: {okLabel}");
    }
    foreach (var badLabel in new string?[] { "关闭", "Close", "取消", "删除", "云下载", "全部文件", "", null })
    {
        AssertTrue(!PikPakService.IsSafeStartupDismissLabel(badLabel), $"Unsafe dismiss label rejected: {badLabel ?? "(null)"}");
    }

    foreach (var title in new[] { "选择文件夹", "Select Folder", "选择保存位置", "选择目标文件夹" })
    {
        AssertTrue(PikPakService.IsFolderSelectorTitleText(title), $"FolderSelector title recognized: {title}");
    }
    foreach (var nonTitle in new string?[] { "高速云下载", "删除文件吗", "", null })
    {
        AssertTrue(!PikPakService.IsFolderSelectorTitleText(nonTitle), $"Non-FolderSelector title rejected: {nonTitle ?? "(null)"}");
    }

    AssertTrue(!PikPakService.IsConfirmButtonBelowTextarea(534, 720, 1.5), "Reject upper modal element above textarea bottom");
    AssertTrue(PikPakService.IsConfirmButtonBelowTextarea(818, 720, 1.5), "Accept confirm button below textarea (818)");
    AssertTrue(PikPakService.IsConfirmButtonBelowTextarea(902, 720, 1.5), "Accept confirm button below textarea (902)");
    AssertTrue(PikPakService.IsConfirmButtonBelowTextarea(534, 0, 1.5), "Accept when textareaBottom is 0");

    // Cloud save readiness wait tests (Stage 4)
    AssertTrue(!PikPakService.EvaluateCloudSaveReadiness(6, 9, hasBatchTasks: false, consecutiveStablePolls: 2, elapsedSeconds: 10, maxWaitSeconds: 72).Ready,
        "Must NOT start downloading when only 6/9 finished at 10s");
    AssertTrue(!PikPakService.EvaluateCloudSaveReadiness(9, 9, hasBatchTasks: false, consecutiveStablePolls: 1, elapsedSeconds: 15, maxWaitSeconds: 72).Ready,
        "Needs 2 consecutive stable polls even when 9/9 reached");
    AssertTrue(PikPakService.EvaluateCloudSaveReadiness(9, 9, hasBatchTasks: false, consecutiveStablePolls: 2, elapsedSeconds: 18, maxWaitSeconds: 72).Ready,
        "Ready when 9/9 saved and 2 stable polls");
    AssertTrue(PikPakService.EvaluateCloudSaveReadiness(8, 9, hasBatchTasks: false, consecutiveStablePolls: 2, elapsedSeconds: 75, maxWaitSeconds: 72).Ready,
        "Graceful partial readiness when elapsed >= maxWait and stable=2");
    AssertTrue(!PikPakService.EvaluateCloudSaveReadiness(1, 1, hasBatchTasks: true, consecutiveStablePolls: 1, elapsedSeconds: 8, maxWaitSeconds: 35).Ready,
        "Batch collection requires 2 consecutive stable polls");
    AssertTrue(PikPakService.EvaluateCloudSaveReadiness(1, 1, hasBatchTasks: true, consecutiveStablePolls: 2, elapsedSeconds: 11, maxWaitSeconds: 35).Ready,
        "Batch collection ready after 2 consecutive stable polls");

    // Episode conflict guard tests (Stage 5)
    var ep03Task = new DownloadTaskItem { Title = "[LoliHouse] Juuou Mujin Dandivine - 03 [WebRip 1080p].mkv", EpisodeDisplay = "EP 03" };
    var ep3Task = new DownloadTaskItem { Title = "[ANi] Test - 03 [1080p].mp4", EpisodeDisplay = "EP 3" };
    var batchTask = new DownloadTaskItem { Title = "[LoliHouse] Show [01-12 合集]", EpisodeDisplay = "合集" };
    AssertTrue(PikPakService.HasConflictingEpisodeNumber("[LoliHouse] Juuou Mujin Dandivine - 09 [WebRip 1080p].mkv", ep03Task),
        "EP 03 must reject episode 09 label");
    AssertTrue(!PikPakService.HasConflictingEpisodeNumber("[LoliHouse] Juuou Mujin Dandivine - 03 [WebRip 1080p].mkv", ep03Task),
        "EP 03 allows episode 03 label");
    AssertTrue(!PikPakService.HasConflictingEpisodeNumber("[ANi] Test - 03 [1080p].mp4", ep3Task),
        "EP 3 allows zero-padded 03 label");
    AssertTrue(!PikPakService.HasConflictingEpisodeNumber("[LoliHouse] Juuou Mujin Dandivine - 09 [WebRip 1080p].mkv", batchTask),
        "Batch collection allows episode 09 label");

    Console.WriteLine("[PASS] PikPak window candidate scoring & safe startup dismiss labels");
}

// 8. Season classification & persistent disk poster cache tests
{
    var refDate = new DateTime(2026, 12, 11);
    AssertTrue(MikanParser.IsLatestOrFutureSeason(2026, "秋", refDate), "2026 秋 is latest on 2026-12-11");
    AssertTrue(MikanParser.IsLatestOrFutureSeason(2027, "冬", refDate), "2027 冬 is future on 2026-12-11");
    AssertTrue(!MikanParser.IsLatestOrFutureSeason(2026, "夏", refDate), "2026 夏 is NOT latest on 2026-12-11");
    AssertTrue(MikanParser.IsHistoricalSeason(2026, "夏", refDate), "2026 夏 is historical on 2026-12-11");
    AssertTrue(MikanParser.IsHistoricalSeason(2026, "春", refDate), "2026 春 is historical on 2026-12-11");
    AssertTrue(MikanParser.IsHistoricalSeason(2026, "冬", refDate), "2026 冬 is historical on 2026-12-11");
    AssertTrue(MikanParser.IsHistoricalSeason(2025, "秋", refDate), "2025 秋 is historical on 2026-12-11");

    var midYear = new DateTime(2026, 4, 15);
    AssertTrue(MikanParser.IsLatestOrFutureSeason(2026, "春", midYear), "2026 春 is latest on 2026-04-15");
    AssertTrue(MikanParser.IsLatestOrFutureSeason(2026, "夏", midYear), "2026 夏 is future on 2026-04-15");
    AssertTrue(MikanParser.IsHistoricalSeason(2026, "冬", midYear), "2026 冬 is historical on 2026-04-15");

    var k1 = PosterCacheService.BuildCoverCacheKey("https://mikanani.me/images/Bangumi/202607/show.jpg?width=400");
    var k2 = PosterCacheService.BuildCoverCacheKey("https://mikanime.tv/images/Bangumi/202607/show.jpg?width=400");
    AssertTrue(!string.IsNullOrEmpty(k1), "Cover cache key non-empty");
    AssertEq(k1, k2, "Mirror-agnostic cover cache key across mikanani.me & mikanime.tv");

    var tempCacheDir = Path.Combine(Path.GetTempPath(), $"mikan-cache-test-{Guid.NewGuid():N}");
    try
    {
        var cacheSvc = new PosterCacheService(tempCacheDir);
        var inputCards = new List<BangumiCard>
        {
            new()
            {
                Id = "4101",
                Title = "测试历史番剧A",
                CoverPath = "/images/Bangumi/202607/show.jpg?width=400",
                CoverUrl = "https://mikanani.me/images/Bangumi/202607/show.jpg?width=400",
                PageUrl = "https://mikanani.me/Home/Bangumi/4101",
                UpdateText = "2026/09/20 更新",
                SeasonLabel = "2026 夏"
            }
        };
        cacheSvc.SaveSeason(2026, "夏", inputCards);
        AssertTrue(cacheSvc.TryLoadSeason(2026, "夏", "https://mikanime.tv", out var loadedCards), "TryLoadSeason succeeds");
        AssertEq(loadedCards.Count, 1, "Loaded card count");
        AssertEq(loadedCards[0].Id, "4101", "Loaded card Id");
        AssertEq(loadedCards[0].Title, "测试历史番剧A", "Loaded card Title");
        AssertEq(loadedCards[0].UpdateText, "2026/09/20 更新", "Loaded card UpdateText");
        AssertEq(loadedCards[0].SeasonLabel, "2026 夏", "Loaded card SeasonLabel");
        AssertEq(loadedCards[0].CoverUrl, "https://mikanime.tv/images/Bangumi/202607/show.jpg?width=400", "Re-hydrated mirror CoverUrl");
        AssertEq(loadedCards[0].PageUrl, "https://mikanime.tv/Home/Bangumi/4101", "Re-hydrated mirror PageUrl");

        cacheSvc.SaveCoverBytes("https://mikanani.me/images/Bangumi/202607/show.jpg?width=400", new byte[] { 1, 2, 3 });
        AssertTrue(!cacheSvc.TryReadCoverBytes("https://mikanani.me/images/Bangumi/202607/show.jpg?width=400", out _), "Reject < 16 bytes cover");

        var sampleBytes = Enumerable.Range(0, 64).Select(i => (byte)i).ToArray();
        cacheSvc.SaveCoverBytes("https://mikanani.me/images/Bangumi/202607/show.jpg?width=400", sampleBytes);
        AssertTrue(cacheSvc.TryReadCoverBytes("https://mikanime.tv/images/Bangumi/202607/show.jpg?width=400", out var readBytes), "Read cached cover via alternate mirror URL");
        AssertTrue(readBytes.SequenceEqual(sampleBytes), "Cached cover bytes roundtrip identically");

        var stats = cacheSvc.GetStats();
        AssertEq(stats.SeasonCount, 1, "CacheStats SeasonCount");
        AssertEq(stats.CoverCount, 1, "CacheStats CoverCount");
        AssertTrue(stats.TotalBytes > 64, "CacheStats TotalBytes includes season + cover");

        cacheSvc.ClearAll();
        var cleared = cacheSvc.GetStats();
        AssertEq(cleared.SeasonCount, 0, "Cleared SeasonCount");
        AssertEq(cleared.CoverCount, 0, "Cleared CoverCount");
        AssertEq(cleared.TotalBytes, 0L, "Cleared TotalBytes");
        AssertTrue(!cacheSvc.TryLoadSeason(2026, "夏", "https://mikanani.me", out _), "Season no longer exists after ClearAll");
    }
    finally
    {
        try { if (Directory.Exists(tempCacheDir)) Directory.Delete(tempCacheDir, recursive: true); } catch { /* ignore */ }
    }
    Console.WriteLine("[PASS] Season classification & persistent PosterCacheService");
}

Console.WriteLine("ALL C# TESTS PASSED!");
