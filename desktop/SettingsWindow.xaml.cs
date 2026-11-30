using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using MikanMagnetApp.Models;
using MikanMagnetApp.Services;

namespace MikanMagnetApp;

public partial class SettingsWindow : Window
{
    private readonly AppConfig _working;
    public AppConfig? SavedConfig { get; private set; }

    public SettingsWindow(AppConfig current)
    {
        InitializeComponent();
        _working = current.Clone();

        BaseUrlBox.Text = _working.BaseUrl;
        ProxyUrlBox.Text = _working.ProxyUrl;
        TimeoutBox.Text = _working.TimeoutSeconds.ToString();

        if (_working.ProxyMode == "custom") ProxyCustomRadio.IsChecked = true;
        else if (_working.ProxyMode == "direct") ProxyDirectRadio.IsChecked = true;
        else ProxySystemRadio.IsChecked = true;

        PikPakExeBox.Text = string.IsNullOrWhiteSpace(_working.PikPakExePath)
            ? PikPakService.DetectLocalPikPakExe()
            : _working.PikPakExePath;
        PikPakCloudFolderBox.Text = _working.PikPakCloudFolderName ?? "番剧下载";
        AutoConfirmCheck.IsChecked = _working.PikPakAutoConfirm;
        AutoDeviceDownloadCheck.IsChecked = _working.PikPakAutoDownloadToDevice;
        CleanupCloudAfterDownloadCheck.IsChecked = _working.PikPakCleanupCloudAfterDownload;
        PikPakConfirmDelayBox.Text = _working.PikPakConfirmDelayMs.ToString();
        PikPakCloudWaitBox.Text = _working.PikPakCloudWaitSeconds.ToString();

        UpdateProxyInputVisibility();
        SourceInitialized += (_, _) =>
        {
            var isDark = !string.Equals(_working.Theme, "Light", StringComparison.OrdinalIgnoreCase);
            App.ApplyWindowTitleBarTheme(this, isDark);
        };
    }

    private string CurrentProxyMode()
    {
        if (ProxyCustomRadio.IsChecked == true) return "custom";
        if (ProxyDirectRadio.IsChecked == true) return "direct";
        return "system";
    }

    private void UpdateProxyInputVisibility()
    {
        if (ProxyPresetsPanel == null || ProxyUrlBox == null) return;
        var isCustom = ProxyCustomRadio.IsChecked == true;
        ProxyPresetsPanel.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
        ProxyUrlBox.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
    }

    private AppConfig BuildCandidateConfig()
    {
        if (!int.TryParse(TimeoutBox.Text.Trim(), out var timeoutSec) || timeoutSec < 3 || timeoutSec > 120)
        {
            throw new ArgumentException("超时时间请输入 3 到 120 之间的整数（秒）");
        }
        if (!int.TryParse(PikPakConfirmDelayBox.Text.Trim(), out var confirmDelay) || confirmDelay < 500 || confirmDelay > 10000)
        {
            throw new ArgumentException("粘贴后等待确认请输入 500 到 10000 之间的整数（毫秒）");
        }
        if (!int.TryParse(PikPakCloudWaitBox.Text.Trim(), out var cloudWaitSec) || cloudWaitSec < 2 || cloudWaitSec > 60)
        {
            throw new ArgumentException("等待云盘完成时间请输入 2 到 60 之间的整数（秒）");
        }

        var next = _working.Clone();
        next.BaseUrl = ConfigService.NormalizeBaseUrl(BaseUrlBox.Text);
        next.ProxyMode = CurrentProxyMode();
        next.ProxyUrl = ConfigService.NormalizeProxyUrl(ProxyUrlBox.Text);
        next.TimeoutSeconds = timeoutSec;
        next.PikPakExePath = (PikPakExeBox.Text ?? "").Trim();
        next.PikPakCloudFolderName = PikPakService.NormalizeCloudFolderName(PikPakCloudFolderBox.Text);
        next.PikPakAutoConfirm = AutoConfirmCheck.IsChecked == true;
        next.PikPakAutoDownloadToDevice = AutoDeviceDownloadCheck.IsChecked == true;
        next.PikPakCleanupCloudAfterDownload = CleanupCloudAfterDownloadCheck.IsChecked == true;
        next.PikPakConfirmDelayMs = confirmDelay;
        next.PikPakCloudWaitSeconds = cloudWaitSec;
        return next;
    }

    private void ShowTestResult(bool ok, string msg)
    {
        TestResultBorder.Visibility = Visibility.Visible;
        TestResultText.Text = msg;
        if (ok)
        {
            TestResultBorder.Background = (Brush)FindResource("GreenSoftBrush");
            TestResultBorder.BorderBrush = (Brush)FindResource("GreenBrush");
            TestResultText.Foreground = (Brush)FindResource("GreenBrush");
        }
        else
        {
            TestResultBorder.Background = (Brush)FindResource("RoseSoftBrush");
            TestResultBorder.BorderBrush = (Brush)FindResource("RoseBrush");
            TestResultText.Foreground = (Brush)FindResource("RoseBrush");
        }
    }

    private void MirrorPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string url) BaseUrlBox.Text = url;
    }

    private void ProxyPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string url)
        {
            ProxyCustomRadio.IsChecked = true;
            ProxyUrlBox.Text = url;
        }
    }

    private void ProxyMode_Changed(object sender, RoutedEventArgs e) => UpdateProxyInputVisibility();

    private void DetectPikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        var detected = PikPakService.DetectLocalPikPakExe();
        if (!string.IsNullOrEmpty(detected))
        {
            PikPakExeBox.Text = detected;
            ShowTestResult(true, $"已自动检测到 PikPak 客户端：{detected}");
        }
        else
        {
            ShowTestResult(false, "未在注册表中找到 PikPak.exe，请点击「浏览...」手动选择。");
        }
    }

    private void BrowsePikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "可执行程序 (*.exe)|*.exe|所有文件 (*.*)|*.*",
            Title = "选择 PikPak.exe"
        };
        if (dlg.ShowDialog(this) == true)
        {
            PikPakExeBox.Text = dlg.FileName;
        }
    }

    private void RestartPikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        var res = PikPakService.RestartPikPakWithAccessibility(PikPakExeBox.Text);
        ShowTestResult(res.Ok, res.Message);
    }

    private async void TestConnBtn_Click(object sender, RoutedEventArgs e)
    {
        TestConnBtn.IsEnabled = false;
        TestResultBorder.Visibility = Visibility.Visible;
        TestResultBorder.Background = (Brush)FindResource("BgSoftBrush");
        TestResultBorder.BorderBrush = (Brush)FindResource("BorderBrushTheme");
        TestResultText.Foreground = (Brush)FindResource("TextBrush");
        TestResultText.Text = "正在测试蜜柑连接...";

        try
        {
            var candidate = BuildCandidateConfig();
            var res = await MikanService.TestConnectionAsync(candidate);
            ShowTestResult(res.Ok, res.Message);
        }
        catch (Exception ex)
        {
            ShowTestResult(false, ex.Message);
        }
        finally
        {
            TestConnBtn.IsEnabled = true;
        }
    }

    private void SaveBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SavedConfig = BuildCandidateConfig();
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            ShowTestResult(false, ex.Message);
        }
    }

    private void CancelBtn_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
