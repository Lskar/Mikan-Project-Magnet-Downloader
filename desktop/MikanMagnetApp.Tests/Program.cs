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
        "InputBorderBrush", "InputHoverBorderBrush", "InputTopShadeBrush"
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
    }
    Console.WriteLine("[PASS] LightTheme & DarkTheme selected-row stripes & input contrast brushes");
}

Console.WriteLine("ALL C# TESTS PASSED!");
