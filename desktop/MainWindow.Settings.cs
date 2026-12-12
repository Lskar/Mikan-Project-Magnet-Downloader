using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using MikanMagnetApp.Models;
using MikanMagnetApp.Services;

namespace MikanMagnetApp;

public partial class MainWindow
{
    private readonly Dictionary<Border, DispatcherTimer> _inlineFeedbackTimers = new();
    private readonly Dictionary<Border, int> _inlineFeedbackTokens = new();
    private int _cacheStatsRequestId;
    private void RefreshSettingsDashboard()
    {
        if (SettingsFavCountText == null || SettingsQueueCountText == null) return;

        SettingsFavCountText.Text = _config.FavoriteBangumis.Count.ToString();
        SettingsQueueCountText.Text = _downloadQueue.Count.ToString();

        var host = _config.BaseUrl.Replace("https://", "", StringComparison.OrdinalIgnoreCase)
            .Replace("http://", "", StringComparison.OrdinalIgnoreCase);
        var proxyLabel = _config.ProxyMode switch
        {
            "custom" => $"自定义代理 ({_config.ProxyUrl})",
            "direct" => "直连模式",
            _ => "跟随系统代理"
        };
        SettingsNetSummaryText.Text = $"{host} · {proxyLabel}";

        var folderText = string.IsNullOrWhiteSpace(_config.PikPakCloudFolderName)
            ? "默认文件夹"
            : _config.PikPakCloudFolderName;
        var exeReady = !string.IsNullOrWhiteSpace(_config.PikPakExePath) ||
                       !string.IsNullOrWhiteSpace(PikPakService.DetectLocalPikPakExe());
        SettingsPikPakSummaryText.Text = exeReady
            ? $"保存至「{folderText}」· 超时 {_config.PikPakCloudWaitSeconds}s"
            : "点击配置 PikPak 客户端路径与自动化选项";

        SettingsQueueSummaryText.Text = _downloadQueue.Count > 0
            ? $"当前队列 {_downloadQueue.Count} 项 · 查看与管理日志"
            : "当前队列为空 · 查看 PikPak 执行日志";

        SettingsHistorySummaryText.Text = $"共 {_config.SearchHistory.Count} 条记录 · 点击清空";
        var reqId = ++_cacheStatsRequestId;
        var diskCache = _mikanService.DiskCache;
        _ = System.Threading.Tasks.Task.Run(() => diskCache.GetStats()).ContinueWith(t =>
        {
            if (t.IsFaulted || t.IsCanceled) return;
            var cacheStats = t.Result;
            Dispatcher.BeginInvoke(() =>
            {
                if (reqId != _cacheStatsRequestId || SettingsCacheSummaryText == null) return;
                SettingsCacheSummaryText.Text = (cacheStats.SeasonCount > 0 || cacheStats.CoverCount > 0)
                    ? $"已缓存 {cacheStats.SeasonCount} 季 · {cacheStats.CoverCount} 张海报 ({PosterCacheService.FormatBytes(cacheStats.TotalBytes)})"
                    : "暂无本地缓存 · 点击清理";
            }, DispatcherPriority.Background);
        });

        if (SettingsBackupSummaryText != null)
        {
            SettingsBackupSummaryText.Text = $"追番 {_config.FavoriteBangumis.Count} 部 · 历史 {_config.SearchHistory.Count} 条 · 换机迁移";
        }
        if (SettingsBackupStatsText != null)
        {
            var themeText = string.Equals(_config.Theme, "Dark", StringComparison.OrdinalIgnoreCase) ? "深色主题" : "浅色主题";
            SettingsBackupStatsText.Text =
                $"追番收藏 {_config.FavoriteBangumis.Count} 部 · 搜索记录 {_config.SearchHistory.Count} 条 · {host} · {themeText} · PikPak 自动化设置";
        }
        if (SettingsBackupPathText != null)
        {
            SettingsBackupPathText.Text = $"当前配置文件：{_configService.ConfigPath}";
        }

        if (SettingsQueueDetailStatusText != null)
        {
            SettingsQueueDetailStatusText.Text = $"当前下载队列共 {_downloadQueue.Count} 项（已勾选 {_downloadQueue.Count(q => q.IsChecked)} 项）";
        }
    }

    private void OpenSettingsSubPanel(string panel)
    {
        SettingsBentoHome.Visibility = panel == "home" ? Visibility.Visible : Visibility.Collapsed;
        SettingsNetworkPanel.Visibility = panel == "network" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPikPakPanel.Visibility = panel == "pikpak" ? Visibility.Visible : Visibility.Collapsed;
        SettingsQueueLogPanel.Visibility = panel == "queue" ? Visibility.Visible : Visibility.Collapsed;
        if (SettingsBackupPanel != null)
        {
            SettingsBackupPanel.Visibility = panel == "backup" ? Visibility.Visible : Visibility.Collapsed;
        }
        SettingsPageScroller.ScrollToHome();

        if (panel == "network")
        {
            LoadNetworkFormFromConfig();
            StopInlineFeedbackTimer(SettingsNetworkFeedbackBorder);
            SettingsNetworkFeedbackBorder.Visibility = Visibility.Collapsed;
        }
        else if (panel == "pikpak")
        {
            LoadPikPakFormFromConfig();
            StopInlineFeedbackTimer(SettingsPikPakFeedbackBorder);
            SettingsPikPakFeedbackBorder.Visibility = Visibility.Collapsed;
        }
        else if (panel == "queue")
        {
            LoadQueueLogPreview();
        }
        else if (panel == "backup")
        {
            RefreshSettingsDashboard();
            if (SettingsBackupFeedbackBorder != null)
            {
                StopInlineFeedbackTimer(SettingsBackupFeedbackBorder);
                SettingsBackupFeedbackBorder.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            RefreshSettingsDashboard();
        }

        if (panel != "home" && SettingsBentoFeedbackBorder != null)
        {
            StopInlineFeedbackTimer(SettingsBentoFeedbackBorder);
            SettingsBentoFeedbackBorder.Visibility = Visibility.Collapsed;
        }
    }

    private void LoadNetworkFormFromConfig()
    {
        SetBaseUrlBox.Text = _config.BaseUrl;
        SetProxyUrlBox.Text = _config.ProxyUrl;
        SetTimeoutBox.Text = _config.TimeoutSeconds.ToString();

        if (_config.ProxyMode == "custom") SetProxyCustomRadio.IsChecked = true;
        else if (_config.ProxyMode == "direct") SetProxyDirectRadio.IsChecked = true;
        else SetProxySystemRadio.IsChecked = true;

        UpdateInlineProxyVisibility();
    }

    private void LoadPikPakFormFromConfig()
    {
        SetPikPakExeBox.Text = string.IsNullOrWhiteSpace(_config.PikPakExePath)
            ? PikPakService.DetectLocalPikPakExe()
            : _config.PikPakExePath;
        SetPikPakCloudFolderBox.Text = _config.PikPakCloudFolderName ?? "番剧下载";
        SetAutoConfirmCheck.IsChecked = _config.PikPakAutoConfirm;
        SetAutoDeviceDownloadCheck.IsChecked = _config.PikPakAutoDownloadToDevice;
        SetCleanupCloudAfterDownloadCheck.IsChecked = _config.PikPakCleanupCloudAfterDownload;
        SetPikPakConfirmDelayBox.Text = _config.PikPakConfirmDelayMs.ToString();
        SetPikPakCloudWaitBox.Text = _config.PikPakCloudWaitSeconds.ToString();
    }

    private void LoadQueueLogPreview()
    {
        RefreshSettingsDashboard();
        var logPath = Path.Combine(ConfigService.ResolveDataDirectory(), "pikpak-auto.log");
        if (File.Exists(logPath))
        {
            try
            {
                var lines = File.ReadAllLines(logPath);
                SettingsLogPreviewBox.Text = lines.Length == 0
                    ? "(pikpak-auto.log 暂无日志记录)"
                    : string.Join("\r\n", lines.TakeLast(120));
                SettingsLogPreviewBox.ScrollToEnd();
            }
            catch (Exception ex)
            {
                SettingsLogPreviewBox.Text = $"读取日志失败：{ex.Message}";
            }
        }
        else
        {
            SettingsLogPreviewBox.Text = $"暂无运行日志文件：{logPath}";
        }
    }

    private void UpdateInlineProxyVisibility()
    {
        if (SetProxyPresetsPanel == null || SetProxyUrlBox == null) return;
        var isCustom = SetProxyCustomRadio.IsChecked == true;
        SetProxyPresetsPanel.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
        SetProxyUrlBox.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
    }

    private void StopInlineFeedbackTimer(Border border)
    {
        if (border == null) return;
        if (_inlineFeedbackTimers.TryGetValue(border, out var existing))
        {
            existing.Stop();
            _inlineFeedbackTimers.Remove(border);
        }
        border.BeginAnimation(UIElement.OpacityProperty, null);
        border.Opacity = 1.0;
    }

    private void ShowInlineFeedback(Border border, TextBlock label, bool? ok, string msg)
    {
        StopInlineFeedbackTimer(border);
        var nextToken = _inlineFeedbackTokens.TryGetValue(border, out var prev) ? prev + 1 : 1;
        _inlineFeedbackTokens[border] = nextToken;

        border.Opacity = 1.0;
        border.Visibility = Visibility.Visible;
        label.Text = msg;
        if (ok == true)
        {
            border.SetResourceReference(Border.BackgroundProperty, "GreenSoftBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "GreenBrush");
            label.SetResourceReference(TextBlock.ForegroundProperty, "GreenBrush");
        }
        else if (ok == false)
        {
            border.SetResourceReference(Border.BackgroundProperty, "RoseSoftBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "RoseBrush");
            label.SetResourceReference(TextBlock.ForegroundProperty, "RoseBrush");
        }
        else
        {
            border.SetResourceReference(Border.BackgroundProperty, "BgSoftBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "BorderBrushTheme");
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        }

        if (!ok.HasValue) return;

        var timer = new DispatcherTimer
        {
            Interval = ok == true ? TimeSpan.FromSeconds(4) : TimeSpan.FromSeconds(6)
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _inlineFeedbackTimers.Remove(border);
            if (!_inlineFeedbackTokens.TryGetValue(border, out var cur) || cur != nextToken)
            {
                return;
            }

            var fadeOut = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            fadeOut.Completed += (_, _) =>
            {
                if (_inlineFeedbackTokens.TryGetValue(border, out var latest) && latest == nextToken)
                {
                    border.Visibility = Visibility.Collapsed;
                    border.BeginAnimation(UIElement.OpacityProperty, null);
                    border.Opacity = 1.0;
                }
            };
            border.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        };
        _inlineFeedbackTimers[border] = timer;
        timer.Start();
    }

    private string CurrentInlineProxyMode()
    {
        if (SetProxyCustomRadio.IsChecked == true) return "custom";
        if (SetProxyDirectRadio.IsChecked == true) return "direct";
        return "system";
    }

    private AppConfig BuildNetworkCandidateConfig()
    {
        if (!int.TryParse(SetTimeoutBox.Text.Trim(), out var timeoutSec) || timeoutSec < 3 || timeoutSec > 120)
        {
            throw new ArgumentException("超时时间请输入 3 到 120 之间的整数（秒）");
        }

        CaptureWindowLayout();
        var next = _config.Clone();
        next.BaseUrl = ConfigService.NormalizeBaseUrl(SetBaseUrlBox.Text);
        next.ProxyMode = CurrentInlineProxyMode();
        next.ProxyUrl = ConfigService.NormalizeProxyUrl(SetProxyUrlBox.Text);
        next.TimeoutSeconds = timeoutSec;
        return next;
    }

    private void OpenSettingsNetworkBtn_Click(object sender, RoutedEventArgs e) => OpenSettingsSubPanel("network");
    private void OpenSettingsPikPakBtn_Click(object sender, RoutedEventArgs e) => OpenSettingsSubPanel("pikpak");
    private void OpenSettingsQueueLogBtn_Click(object sender, RoutedEventArgs e) => OpenSettingsSubPanel("queue");
    private void OpenSettingsBackupBtn_Click(object sender, RoutedEventArgs e) => OpenSettingsSubPanel("backup");
    private void SettingsSubBackBtn_Click(object sender, RoutedEventArgs e) => OpenSettingsSubPanel("home");

    private void InlineMirrorPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string url) SetBaseUrlBox.Text = url;
    }

    private void InlineProxyPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string url)
        {
            SetProxyCustomRadio.IsChecked = true;
            SetProxyUrlBox.Text = url;
        }
    }

    private void InlineProxyMode_Changed(object sender, RoutedEventArgs e) => UpdateInlineProxyVisibility();

    private void SaveNetworkSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var oldBase = _config.BaseUrl;
            var oldProxyMode = _config.ProxyMode;
            var oldProxyUrl = _config.ProxyUrl;

            var candidate = BuildNetworkCandidateConfig();
            _config = _configService.Save(candidate);
            _mikanService.UpdateConfig(_config);

            if (!string.Equals(oldBase, _config.BaseUrl, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(oldProxyMode, _config.ProxyMode, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(oldProxyUrl, _config.ProxyUrl, StringComparison.OrdinalIgnoreCase))
            {
                _seasonCache.Clear();
                _hasLoadedRecommendOnce = false;
            }

            RefreshSettingsDashboard();
            ShowInlineFeedback(SettingsNetworkFeedbackBorder, SettingsNetworkFeedbackText, true, "网络与镜像源设置已保存");
            ShowToast("网络设置已保存");
        }
        catch (Exception ex)
        {
            ShowInlineFeedback(SettingsNetworkFeedbackBorder, SettingsNetworkFeedbackText, false, ex.Message);
        }
    }

    private async void TestInlineConnectionBtn_Click(object sender, RoutedEventArgs e)
    {
        var isOnNetworkSub = SettingsNetworkPanel.Visibility == Visibility.Visible;
        var targetBorder = isOnNetworkSub ? SettingsNetworkFeedbackBorder : SettingsBentoFeedbackBorder;
        var targetLabel = isOnNetworkSub ? SettingsNetworkFeedbackText : SettingsBentoFeedbackText;

        ShowInlineFeedback(targetBorder, targetLabel, null, "正在测试蜜柑计划站点连接...");
        try
        {
            var candidate = isOnNetworkSub ? BuildNetworkCandidateConfig() : _config.Clone();
            var res = await MikanService.TestConnectionAsync(candidate);
            ShowInlineFeedback(targetBorder, targetLabel, res.Ok, res.Message);
        }
        catch (Exception ex)
        {
            ShowInlineFeedback(targetBorder, targetLabel, false, ex.Message);
        }
    }

    private void InlineDetectPikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        var detected = PikPakService.DetectLocalPikPakExe();
        if (!string.IsNullOrEmpty(detected))
        {
            SetPikPakExeBox.Text = detected;
            ShowInlineFeedback(SettingsPikPakFeedbackBorder, SettingsPikPakFeedbackText, true, $"已自动检测到 PikPak 客户端：{detected}");
        }
        else
        {
            ShowInlineFeedback(SettingsPikPakFeedbackBorder, SettingsPikPakFeedbackText, false, "未在注册表中找到 PikPak.exe，请点击「浏览...」手动选择。");
        }
    }

    private void InlineBrowsePikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "可执行程序 (*.exe)|*.exe|所有文件 (*.*)|*.*",
            Title = "选择 PikPak.exe"
        };
        if (dlg.ShowDialog(this) == true)
        {
            SetPikPakExeBox.Text = dlg.FileName;
        }
    }

    private void InlineRestartPikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        var res = PikPakService.RestartPikPakWithAccessibility(SetPikPakExeBox.Text);
        ShowInlineFeedback(SettingsPikPakFeedbackBorder, SettingsPikPakFeedbackText, res.Ok, res.Message);
    }

    private void SavePikPakSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!int.TryParse(SetPikPakConfirmDelayBox.Text.Trim(), out var confirmDelay) || confirmDelay < 500 || confirmDelay > 10000)
            {
                throw new ArgumentException("粘贴后等待确认请输入 500 到 10000 之间的整数（毫秒）");
            }
            if (!int.TryParse(SetPikPakCloudWaitBox.Text.Trim(), out var cloudWaitSec) || cloudWaitSec < 2 || cloudWaitSec > 60)
            {
                throw new ArgumentException("等待云盘完成时间请输入 2 到 60 之间的整数（秒）");
            }

            CaptureWindowLayout();
            var next = _config.Clone();
            next.PikPakExePath = (SetPikPakExeBox.Text ?? "").Trim();
            next.PikPakCloudFolderName = PikPakService.NormalizeCloudFolderName(SetPikPakCloudFolderBox.Text);
            next.PikPakAutoConfirm = SetAutoConfirmCheck.IsChecked == true;
            next.PikPakAutoDownloadToDevice = SetAutoDeviceDownloadCheck.IsChecked == true;
            next.PikPakCleanupCloudAfterDownload = SetCleanupCloudAfterDownloadCheck.IsChecked == true;
            next.PikPakConfirmDelayMs = confirmDelay;
            next.PikPakCloudWaitSeconds = cloudWaitSec;

            _config = _configService.Save(next);
            RefreshSettingsDashboard();
            ShowInlineFeedback(SettingsPikPakFeedbackBorder, SettingsPikPakFeedbackText, true, "PikPak 自动化设置已保存");
            ShowToast("PikPak 设置已保存");
        }
        catch (Exception ex)
        {
            ShowInlineFeedback(SettingsPikPakFeedbackBorder, SettingsPikPakFeedbackText, false, ex.Message);
        }
    }

    private void OpenDataDirBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dir = ConfigService.ResolveDataDirectory();
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowToast($"打开目录失败：{ex.Message}");
        }
    }

    private void OpenPikPakLogBtn_Click(object sender, RoutedEventArgs e)
    {
        var logPath = Path.Combine(ConfigService.ResolveDataDirectory(), "pikpak-auto.log");
        if (!File.Exists(logPath))
        {
            ShowToast("暂无 pikpak-auto.log 运行日志");
            return;
        }
        LaunchUri(logPath);
    }

    private void SettingsClearHistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_config.SearchHistory.Count == 0)
        {
            ShowToast("当前没有搜索历史记录");
            return;
        }
        CaptureWindowLayout();
        _config.SearchHistory.Clear();
        _config = _configService.Save(_config);
        RenderHistoryList();
        RefreshSettingsDashboard();
        ShowToast("已清空全部搜索历史");
    }

    private void ClearSeasonCacheBtn_Click(object sender, RoutedEventArgs e)
    {
        _seasonCache.Clear();
        _mikanService.ClearCoverMemoryCache();
        _mikanService.DiskCache.ClearAll();
        _hasLoadedRecommendOnce = false;
        RefreshSettingsDashboard();
        ShowToast("已清理全部本地季度与海报缓存");
    }

    private void ShowBackupActionFeedback(bool? ok, string message)
    {
        var onBackupSub = SettingsBackupPanel != null && SettingsBackupPanel.Visibility == Visibility.Visible;
        var border = onBackupSub ? SettingsBackupFeedbackBorder : SettingsBentoFeedbackBorder;
        var label = onBackupSub ? SettingsBackupFeedbackText : SettingsBentoFeedbackText;
        if (border != null && label != null)
        {
            ShowInlineFeedback(border, label, ok, message);
        }
    }

    private void ExportBackupBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "导出蜜柑磁链助手数据备份",
            Filter = "蜜柑磁链助手备份 (*.json)|*.json|所有文件 (*.*)|*.*",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = $"蜜柑磁链助手-备份-{DateTime.Now:yyyyMMdd-HHmm}.json"
        };
        if (dlg.ShowDialog(this) != true) return;

        try
        {
            CaptureWindowLayout();
            var pkg = _configService.ExportBackup(dlg.FileName, _config);
            var msg = $"数据备份已导出到：{dlg.FileName}（含 {pkg.Data.FavoriteBangumis.Count} 部追番、{pkg.Data.SearchHistory.Count} 条搜索记录及全部设置）";
            ShowBackupActionFeedback(true, msg);
            ShowToast("数据备份导出成功");
        }
        catch (Exception ex)
        {
            ShowBackupActionFeedback(false, $"导出数据失败：{ex.Message}");
            ShowToast($"导出失败：{ex.Message}");
        }
    }

    private void QuickRestoreBackupBtn_Click(object sender, RoutedEventArgs e) => RunRestoreBackupFlow(mergeOnly: false);

    private void ImportBackupBtn_Click(object sender, RoutedEventArgs e) =>
        RunRestoreBackupFlow(mergeOnly: RestoreModeMergeRadio?.IsChecked == true);

    private void RunRestoreBackupFlow(bool mergeOnly)
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择要恢复的备份文件",
            Filter = "备份/配置文件 (*.json)|*.json|所有文件 (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != true) return;

        AppBackupPackage pkg;
        try
        {
            pkg = ConfigService.ReadBackupFile(dlg.FileName);
        }
        catch (Exception ex)
        {
            ShowBackupActionFeedback(false, $"无法读取备份文件：{ex.Message}");
            ShowToast($"读取备份失败：{ex.Message}");
            return;
        }

        var localExportTime = pkg.ExportedAtUtc == default
            ? "未知时间"
            : pkg.ExportedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        var modeDesc = mergeOnly
            ? "仅合并追番与搜索记录（保留当前网络/主题/PikPak 设置）"
            : "完整恢复（覆盖当前设置与追番/历史数据，并自动保存恢复前快照）";
        var prompt =
            $"确认从以下备份文件恢复数据？\n\n" +
            $"文件：{Path.GetFileName(dlg.FileName)}\n" +
            $"导出时间：{localExportTime}\n" +
            $"包含内容：{pkg.Data.FavoriteBangumis.Count} 部追番收藏 · {pkg.Data.SearchHistory.Count} 条搜索记录\n" +
            $"恢复方式：{modeDesc}";

        if (MessageBox.Show(this, prompt, "确认恢复数据", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            CaptureWindowLayout();
            var oldConfig = _config.Clone();
            var res = _configService.RestoreFromBackup(pkg, _config, mergeOnly);
            _config = res.RestoredConfig;

            if (!mergeOnly)
            {
                ApplyCurrentTheme();
                _mikanService.UpdateConfig(_config);
                if (!string.Equals(oldConfig.BaseUrl, _config.BaseUrl, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(oldConfig.ProxyMode, _config.ProxyMode, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(oldConfig.ProxyUrl, _config.ProxyUrl, StringComparison.OrdinalIgnoreCase))
                {
                    _seasonCache.Clear();
                    _hasLoadedRecommendOnce = false;
                }
            }

            SyncAllVisibleFavoriteStates();
            RefreshFavoritesCollection();
            RenderHistoryList();
            RefreshSettingsDashboard();

            var summary = mergeOnly
                ? $"已合并恢复：新增 {res.AppliedFavorites} 部追番、{res.AppliedHistory} 条搜索记录（现有设置已保留）。"
                : $"已完整恢复 {res.AppliedFavorites} 部追番、{res.AppliedHistory} 条搜索记录及全部软件设置。";
            if (res.PikPakPathAutoAdjusted)
            {
                summary += string.IsNullOrEmpty(_config.PikPakExePath)
                    ? " 原备份中的 PikPak 路径在本机不存在，已切换为自动检测。"
                    : $" 已自动适配本机 PikPak 路径：{_config.PikPakExePath}。";
            }

            ShowBackupActionFeedback(true, summary);
            ShowToast(mergeOnly ? "已合并恢复追番与历史数据" : "数据与设置恢复成功");
        }
        catch (Exception ex)
        {
            ShowBackupActionFeedback(false, $"恢复数据失败：{ex.Message}");
            ShowToast($"恢复失败：{ex.Message}");
        }
    }
}
