using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using MikanMagnetApp.Models;
using MikanMagnetApp.Services;

namespace MikanMagnetApp;

public partial class MainWindow
{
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
        SettingsCacheSummaryText.Text = $"已缓存 {_seasonCache.Count} 个季度 · 点击清理";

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
        SettingsPageScroller.ScrollToHome();

        if (panel == "network")
        {
            LoadNetworkFormFromConfig();
            SettingsNetworkFeedbackBorder.Visibility = Visibility.Collapsed;
        }
        else if (panel == "pikpak")
        {
            LoadPikPakFormFromConfig();
            SettingsPikPakFeedbackBorder.Visibility = Visibility.Collapsed;
        }
        else if (panel == "queue")
        {
            LoadQueueLogPreview();
        }
        else
        {
            RefreshSettingsDashboard();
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

    private void ShowInlineFeedback(Border border, TextBlock label, bool? ok, string msg)
    {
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
        _hasLoadedRecommendOnce = false;
        RefreshSettingsDashboard();
        ShowToast("已清理季度番组内存缓存");
    }
}
