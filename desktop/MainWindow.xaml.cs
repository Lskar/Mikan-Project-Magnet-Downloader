using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using MikanMagnetApp.Models;
using MikanMagnetApp.Services;

namespace MikanMagnetApp;

public partial class MainWindow : Window
{
    private sealed record FilterDefinition(string Key, string Label, string[]? FixedOrder, bool Dynamic = false);

    private static readonly FilterDefinition[] FilterDefinitions =
    {
        new("resolution", "分辨率", new[] { "2160p", "1080p", "720p", "480p", "未知" }),
        new("format", "封装格式", new[] { "MKV", "MP4", "未知" }),
        new("subtitleLang", "字幕语言", new[] { "简中", "繁中", "简繁", "无字/生肉", "未知" }),
        new("subtitleType", "字幕类型", new[] { "内封", "内嵌", "外挂", "未知" }),
        new("codec", "视频编码", new[] { "HEVC", "AVC", "AV1", "未知" }),
        new("source", "片源类型", new[] { "BDRip", "WEB-DL", "WebRip", "TVRip", "未知" }),
        new("batchMode", "集数类型", new[] { "单集", "合集" }),
        new("subgroup", "字幕组", null, Dynamic: true)
    };

    private readonly ConfigService _configService = new();
    private AppConfig _config;
    private readonly MikanService _mikanService;
    private readonly ObservableCollection<BangumiCard> _bangumiCards = new();
    private readonly ObservableCollection<BangumiCard> _recommendCards = new();
    private readonly ObservableCollection<BangumiCard> _favoriteCards = new();
    private readonly ObservableCollection<DownloadTaskItem> _downloadQueue = new();

    private readonly Dictionary<string, HashSet<string>> _selectedFilters = new();
    private readonly Dictionary<string, List<BangumiCard>> _seasonCache = new(StringComparer.Ordinal);
    private List<BangumiCard> _currentSeasonAllCards = new();
    private List<TorrentItem> _rawItems = new();
    private List<TorrentItem> _filteredItems = new();
    private readonly HashSet<string> _selectedIds = new(StringComparer.OrdinalIgnoreCase);

    private string _mode = "idle"; // "idle" | "search" | "bangumi"
    private string _activeNavTab = "search"; // "search" | "recommend" | "favorites"
    private string _bangumiOriginTab = "search";
    private string _currentQuery = "";
    private string _activeBangumiId = "";
    private string _activeBangumiTitle = "";
    private BangumiCard? _activeBangumiCard;
    private int _selectedYear;
    private string _selectedSeason = "秋";
    private bool _isInitializingSeasonUi;
    private bool _hasLoadedRecommendOnce;
    private bool _suppressFilterEvents;
    private bool _showAllSubgroups;
    private CancellationTokenSource? _activeCts;
    private CancellationTokenSource? _recommendCts;
    private CancellationTokenSource? _favoritesCoverCts;
    private CancellationTokenSource? _pikPakCts;
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(2.6) };

    public MainWindow()
    {
        InitializeComponent();

        _config = _configService.Load();
        RestoreWindowLayout();
        _mikanService = new MikanService(_config);
        BangumiCardsList.ItemsSource = _bangumiCards;
        RecommendCardsList.ItemsSource = _recommendCards;
        FavoritesCardsList.ItemsSource = _favoriteCards;
        DownloadQueueList.ItemsSource = _downloadQueue;
        InitializeSeasonPicker();
        RefreshFavoritesCollection();
        UpdateQueueSummary();

        foreach (var def in FilterDefinitions)
        {
            _selectedFilters[def.Key] = new HashSet<string>(StringComparer.Ordinal);
        }

        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBorder.Visibility = Visibility.Collapsed;
        };

        SourceInitialized += (_, _) => ApplyCurrentTheme();
        Loaded += (_, _) =>
        {
            if (_config.WindowMaximized)
            {
                WindowState = WindowState.Maximized;
            }
            if (MainPageScroller.ViewportHeight > 100)
            {
                RightStickyHost.MaxHeight = Math.Max(320.0, MainPageScroller.ViewportHeight - 16.0);
            }
            UpdateRightStickyPosition();
        };
        Closing += (_, _) => SaveWindowLayout();
        Closed += (_, _) =>
        {
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            _recommendCts?.Cancel();
            _recommendCts?.Dispose();
            _favoritesCoverCts?.Cancel();
            _favoritesCoverCts?.Dispose();
            _pikPakCts?.Cancel();
            _pikPakCts?.Dispose();
            _mikanService.Dispose();
            Application.Current?.Shutdown();
        };

        RenderHistoryBar();
        RenderFilterRows();
    }

    private void RestoreWindowLayout()
    {
        var maxW = Math.Max(MinWidth, SystemParameters.VirtualScreenWidth);
        var maxH = Math.Max(MinHeight, SystemParameters.VirtualScreenHeight);

        if (_config.WindowWidth.HasValue)
        {
            Width = Math.Clamp(_config.WindowWidth.Value, MinWidth, maxW);
        }
        if (_config.WindowHeight.HasValue)
        {
            Height = Math.Clamp(_config.WindowHeight.Value, MinHeight, maxH);
        }

        if (_config.WindowLeft.HasValue && _config.WindowTop.HasValue)
        {
            var left = _config.WindowLeft.Value;
            var top = _config.WindowTop.Value;
            var vLeft = SystemParameters.VirtualScreenLeft;
            var vTop = SystemParameters.VirtualScreenTop;
            var vRight = vLeft + SystemParameters.VirtualScreenWidth;
            var vBottom = vTop + SystemParameters.VirtualScreenHeight;

            if (left + Width >= vLeft + 80 && left <= vRight - 80 &&
                top + 40 >= vTop && top <= vBottom - 60)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
            }
        }

        if (_config.RightPanelRatio.HasValue)
        {
            var rightRatio = Math.Clamp(_config.RightPanelRatio.Value, 0.18, 0.65);
            var leftRatio = 1.0 - rightRatio;
            LeftWorkspaceColumn.Width = new GridLength(leftRatio, GridUnitType.Star);
            RightOrganizerColumn.Width = new GridLength(rightRatio, GridUnitType.Star);
        }
    }

    private void CaptureWindowLayout()
    {
        if (!IsLoaded) return;

        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;

        if (!bounds.IsEmpty && bounds.Width >= MinWidth && bounds.Height >= MinHeight)
        {
            _config.WindowWidth = Math.Round(bounds.Width);
            _config.WindowHeight = Math.Round(bounds.Height);
            _config.WindowLeft = Math.Round(bounds.Left);
            _config.WindowTop = Math.Round(bounds.Top);
        }
        _config.WindowMaximized = WindowState == WindowState.Maximized;

        var totalW = LeftWorkspaceColumn.ActualWidth + RightOrganizerColumn.ActualWidth;
        if (totalW > 100)
        {
            _config.RightPanelRatio = Math.Round(Math.Clamp(RightOrganizerColumn.ActualWidth / totalW, 0.18, 0.65), 4);
        }
    }

    private void SaveWindowLayout()
    {
        try
        {
            CaptureWindowLayout();
            _config = _configService.Save(_config);
        }
        catch
        {
            // Ignore layout save errors during shutdown
        }
    }

    private void ApplyCurrentTheme()
    {
        App.ApplyTheme(_config.Theme);
        var isDark = !string.Equals(_config.Theme, "Light", StringComparison.OrdinalIgnoreCase);
        App.ApplyWindowTitleBarTheme(this, isDark);
        ThemeIconPath.Data = (Geometry)FindResource(isDark ? "IconSun" : "IconMoon");
    }

    private void ShowToast(string message)
    {
        ToastText.Text = message;
        ToastBorder.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void SetStatus(string kind, string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            StatusBanner.Visibility = Visibility.Collapsed;
            return;
        }

        StatusText.Text = message;
        if (kind == "error")
        {
            StatusBanner.SetResourceReference(Border.BackgroundProperty, "RoseSoftBrush");
            StatusBanner.SetResourceReference(Border.BorderBrushProperty, "RoseBrush");
            StatusText.SetResourceReference(TextBlock.ForegroundProperty, "RoseBrush");
            StatusIconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "RoseBrush");
        }
        else if (kind == "warning")
        {
            StatusBanner.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
            StatusBanner.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            StatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            StatusIconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "AccentBrush");
        }
        else
        {
            StatusBanner.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
            StatusBanner.SetResourceReference(Border.BorderBrushProperty, "BorderBrushTheme");
            StatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            StatusIconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "AccentBrush");
        }
        StatusBanner.Visibility = Visibility.Visible;
    }

    private void SaveSearchHistory(string query)
    {
        var list = new List<string> { query };
        foreach (var item in _config.SearchHistory)
        {
            if (!string.Equals(item, query, StringComparison.OrdinalIgnoreCase))
            {
                list.Add(item);
            }
            if (list.Count >= 8) break;
        }
        CaptureWindowLayout();
        _config.SearchHistory = list;
        _config = _configService.Save(_config);
        RenderHistoryBar();
    }

    private void RenderHistoryBar()
    {
        HistoryWrap.Children.Clear();
        if (_config.SearchHistory.Count == 0)
        {
            HistoryBar.Visibility = Visibility.Collapsed;
            return;
        }

        HistoryBar.Visibility = Visibility.Visible;
        foreach (var q in _config.SearchHistory)
        {
            var btn = new Button
            {
                Style = (Style)FindResource("SmallActionButtonStyle"),
                Content = q,
                Tag = q,
                Margin = new Thickness(0, 0, 6, 0)
            };
            btn.Click += async (_, _) =>
            {
                SearchInputBox.Text = q;
                await PerformSearchAsync(q);
            };
            HistoryWrap.Children.Add(btn);
        }
    }

    private static string GetItemFacetValue(TorrentItem item, string key) => key switch
    {
        "resolution" => item.Resolution,
        "format" => item.Format,
        "subtitleLang" => item.SubtitleLang,
        "subtitleType" => item.SubtitleType,
        "codec" => item.Codec,
        "source" => item.Source,
        "batchMode" => item.IsBatch ? "合集" : "单集",
        "subgroup" => item.Subgroup,
        _ => "未知"
    };

    private async Task PerformSearchAsync(string rawQuery)
    {
        var q = (rawQuery ?? "").Trim();
        if (string.IsNullOrEmpty(q))
        {
            ShowToast("请输入要搜索的番剧名字");
            SearchInputBox.Focus();
            return;
        }

        _activeCts?.Cancel();
        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();
        var ct = _activeCts.Token;

        _currentQuery = q;
        _mode = "search";
        _activeBangumiId = "";
        _activeBangumiTitle = "";
        _selectedIds.Clear();
        ResetAllFilters();
        RenderFilterRows();
        SetStatus("", null);
        SetLoadingState(true, "正在从蜜柑计划抓取番剧与磁链...");

        try
        {
            var sourceMode = (SourceCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "auto";
            var res = await _mikanService.SearchAsync(q, sourceMode, ct);

            SaveSearchHistory(q);
            _bangumiCards.Clear();
            foreach (var bg in res.Bangumis)
            {
                bg.IsFavorite = IsBangumiFavorited(bg.Id);
                _bangumiCards.Add(bg);
            }
            _ = LoadBangumiCoversAsync(_bangumiCards.ToList(), ct);

            _rawItems = res.Items;
            if (res.Warnings.Count > 0)
            {
                SetStatus("warning", string.Join("；", res.Warnings));
            }

            SetLoadingState(false);
            RenderBangumiSection();
            ApplyFiltersAndSort();
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer search
        }
        catch (Exception ex)
        {
            SetLoadingState(false);
            _rawItems = new List<TorrentItem>();
            _filteredItems = new List<TorrentItem>();
            SetStatus("error", $"搜索失败：{ex.Message}");
            RenderBangumiSection();
            ApplyFiltersAndSort();
        }
    }

    private async Task LoadBangumiDetailAsync(string bangumiId, BangumiCard? sourceCard = null)
    {
        _activeCts?.Cancel();
        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();
        var ct = _activeCts.Token;

        _mode = "bangumi";
        _activeBangumiId = bangumiId;
        var matched = sourceCard
            ?? _bangumiCards.FirstOrDefault(b => b.Id == bangumiId)
            ?? _currentSeasonAllCards.FirstOrDefault(b => b.Id == bangumiId)
            ?? _favoriteCards.FirstOrDefault(b => b.Id == bangumiId);
        _activeBangumiTitle = matched?.Title ?? $"番剧 #{bangumiId}";
        _activeBangumiCard = matched ?? new BangumiCard
        {
            Id = bangumiId,
            Title = _activeBangumiTitle,
            PageUrl = $"{_config.BaseUrl}/Home/Bangumi/{bangumiId}",
            IsFavorite = IsBangumiFavorited(bangumiId)
        };
        DetailCoverImage.Source = matched?.CoverImage;
        foreach (var card in _bangumiCards)
        {
            card.IsActive = card.Id == bangumiId;
        }

        _selectedIds.Clear();
        ResetAllFilters();
        RenderFilterRows();
        SetStatus("", null);
        SetLoadingState(true, "正在展开该番剧全部字幕组与剧集...");
        RenderBangumiSection();

        try
        {
            var detail = await _mikanService.GetBangumiDetailAsync(bangumiId, expandAll: true, ct);
            _activeBangumiTitle = detail.Title;
            _activeBangumiCard = new BangumiCard
            {
                Id = bangumiId,
                Title = detail.Title,
                CoverPath = string.IsNullOrWhiteSpace(detail.CoverPath) ? (_activeBangumiCard?.CoverPath ?? "") : detail.CoverPath,
                CoverUrl = string.IsNullOrWhiteSpace(detail.CoverUrl) ? (_activeBangumiCard?.CoverUrl ?? "") : detail.CoverUrl,
                PageUrl = string.IsNullOrWhiteSpace(detail.PageUrl) ? (_activeBangumiCard?.PageUrl ?? "") : detail.PageUrl,
                UpdateText = _activeBangumiCard?.UpdateText ?? "",
                SeasonLabel = _activeBangumiCard?.SeasonLabel ?? "",
                CoverImage = matched?.CoverImage,
                IsFavorite = IsBangumiFavorited(bangumiId)
            };
            _rawItems = detail.Items;

            if (matched?.CoverImage != null)
            {
                DetailCoverImage.Source = matched.CoverImage;
            }
            else if (!string.IsNullOrEmpty(detail.CoverUrl))
            {
                var fetchedBmp = await _mikanService.FetchCoverImageAsync(detail.CoverUrl, ct);
                DetailCoverImage.Source = fetchedBmp;
                if (_activeBangumiCard != null) _activeBangumiCard.CoverImage = fetchedBmp;
            }

            if (detail.Warnings.Count > 0)
            {
                SetStatus("warning", string.Join("；", detail.Warnings));
            }

            SetLoadingState(false);
            RenderBangumiSection();
            ApplyFiltersAndSort();
        }
        catch (OperationCanceledException)
        {
            // Superseded
        }
        catch (Exception ex)
        {
            SetLoadingState(false);
            SetStatus("error", $"加载番剧详情失败：{ex.Message}");
        }
    }

    private async Task LoadBangumiCoversAsync(List<BangumiCard> cards, CancellationToken ct)
    {
        using var sem = new SemaphoreSlim(4);
        var tasks = cards.Select(async card =>
        {
            if (string.IsNullOrWhiteSpace(card.CoverUrl))
            {
                card.IsCoverLoading = false;
                return;
            }
            await sem.WaitAsync(ct);
            try
            {
                var bmp = await _mikanService.FetchCoverImageAsync(card.CoverUrl, ct);
                if (!ct.IsCancellationRequested)
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        card.CoverImage = bmp;
                        card.IsCoverLoading = false;
                    });
                }
            }
            catch
            {
                // Keep vector placeholder
            }
            finally
            {
                sem.Release();
            }
        });
        await Task.WhenAll(tasks);
    }

    private void SetLoadingState(bool loading, string? message = null)
    {
        SearchBtn.IsEnabled = !loading;
        if (loading)
        {
            ResultSummaryText.Text = message ?? "正在抓取数据...";
            ResultsListHost.Children.Clear();
            EmptyTitleText.Text = "正在抓取并解析...";
            EmptyDescText.Text = "如遇连接较慢，可在右上角「网络设置」切换镜像站 (mikanime.tv) 或代理模式";
            EmptyStatePanel.Visibility = Visibility.Visible;
        }
    }

    private void RenderBangumiSection()
    {
        if (_bangumiCards.Count == 0 && _mode != "bangumi")
        {
            BangumiSection.Visibility = Visibility.Collapsed;
            return;
        }

        BangumiSection.Visibility = Visibility.Visible;
        if (_mode == "bangumi")
        {
            BackToSearchBtn.Visibility = _bangumiOriginTab == "search" && string.IsNullOrWhiteSpace(_currentQuery)
                ? Visibility.Collapsed
                : Visibility.Visible;
            BackToSearchBtnText.Text = _bangumiOriginTab switch
            {
                "recommend" => "返回推荐列表",
                "favorites" => "返回我的收藏",
                _ => "返回搜索结果"
            };
            BangumiSectionTitle.Text = $"番剧详情：{_activeBangumiTitle}";
            BangumiDetailBanner.Visibility = Visibility.Visible;
            DetailTitleText.Text = _activeBangumiTitle;
            DetailSubText.Text = $"共抓取 {_rawItems.Count} 条磁链资源";
            UpdateDetailFavoriteButtonUi();
            BangumiCardsScroller.Visibility = Visibility.Collapsed;
        }
        else
        {
            BackToSearchBtn.Visibility = Visibility.Collapsed;
            BangumiSectionTitle.Text = $"匹配到的番剧条目 ({_bangumiCards.Count})";
            BangumiDetailBanner.Visibility = Visibility.Collapsed;
            BangumiCardsScroller.Visibility = Visibility.Visible;
        }
    }

    private UIElement CreateFilterCategoryBlock(FilterDefinition def)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in _rawItems)
        {
            var val = GetItemFacetValue(item, def.Key);
            counts[val] = counts.TryGetValue(val, out var c) ? c + 1 : 1;
        }

        var selectedSet = _selectedFilters[def.Key];
        List<string> options = def.Dynamic
            ? counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.CurrentCulture).Select(kv => kv.Key).ToList()
            : def.FixedOrder!.ToList();

        if (def.Dynamic && selectedSet.Count > 0)
        {
            foreach (var activeOpt in selectedSet)
            {
                if (!options.Contains(activeOpt, StringComparer.Ordinal))
                {
                    options.Add(activeOpt);
                }
            }
        }

        var rowGrid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var label = new TextBlock
        {
            Text = def.Label,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 5, 0, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
        Grid.SetColumn(label, 0);
        rowGrid.Children.Add(label);

        var wrap = new WrapPanel();
        Grid.SetColumn(wrap, 1);

        IEnumerable<string> visibleOptions = def.Dynamic && !_showAllSubgroups
            ? options.Take(12).Concat(options.Skip(12).Where(o => selectedSet.Contains(o)))
            : options;

        foreach (var opt in visibleOptions)
        {
            var cnt = counts.TryGetValue(opt, out var c) ? c : 0;
            var active = selectedSet.Contains(opt);

            var chip = new ToggleButton
            {
                Style = (Style)FindResource("FilterChipToggleStyle"),
                Content = $"{opt} ({cnt})",
                IsChecked = active,
                Opacity = cnt == 0 && !active ? 0.48 : 1.0
            };
            chip.Click += (_, _) =>
            {
                if (chip.IsChecked == true) selectedSet.Add(opt);
                else selectedSet.Remove(opt);
                ApplyFiltersAndSort();
            };
            wrap.Children.Add(chip);
        }

        if (def.Dynamic && options.Count > 12)
        {
            var expandBtn = new Button
            {
                Style = (Style)FindResource("SmallActionButtonStyle"),
                Content = _showAllSubgroups ? "收起字幕组" : $"展开全部 ({options.Count})",
                Margin = new Thickness(0, 0, 7, 7)
            };
            expandBtn.Click += (_, _) =>
            {
                _showAllSubgroups = !_showAllSubgroups;
                RenderFilterRows();
            };
            wrap.Children.Add(expandBtn);
        }

        if (options.Count == 0)
        {
            var emptyTb = new TextBlock
            {
                Text = "暂无数据",
                FontSize = 12,
                Margin = new Thickness(0, 5, 0, 6)
            };
            emptyTb.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            wrap.Children.Add(emptyTb);
        }

        rowGrid.Children.Add(wrap);
        return rowGrid;
    }

    private void RenderFilterRows()
    {
        FilterRowsHost.Children.Clear();
        foreach (var def in FilterDefinitions)
        {
            FilterRowsHost.Children.Add(CreateFilterCategoryBlock(def));
        }
    }

    private void ApplyFiltersAndSort()
    {
        var incTokens = (IncludeKwBox.Text ?? "").Trim().ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var excTokens = (ExcludeKwBox.Text ?? "").Trim().ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        var matched = _rawItems.Where(item =>
        {
            foreach (var def in FilterDefinitions)
            {
                var set = _selectedFilters[def.Key];
                if (set.Count > 0 && !set.Contains(GetItemFacetValue(item, def.Key)))
                {
                    return false;
                }
            }

            if (incTokens.Length > 0 || excTokens.Length > 0)
            {
                var hay = $"{item.Title} {item.Subgroup} {item.Resolution} {item.Format} {item.SubtitleLang}".ToLowerInvariant();
                foreach (var t in incTokens)
                {
                    if (!hay.Contains(t, StringComparison.Ordinal)) return false;
                }
                foreach (var t in excTokens)
                {
                    if (hay.Contains(t, StringComparison.Ordinal)) return false;
                }
            }
            return true;
        });

        var sortTag = (SortCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "ep-asc";
        _filteredItems = sortTag switch
        {
            "ep-desc" => matched.OrderByDescending(i => i.EpisodeNum).ThenByDescending(i => i.PubTimestamp).ToList(),
            "date-desc" => matched.OrderByDescending(i => i.PubTimestamp).ToList(),
            "size-desc" => matched.OrderByDescending(i => i.SizeBytes).ToList(),
            "size-asc" => matched.OrderBy(i => i.SizeBytes).ToList(),
            _ => matched.OrderBy(i => i.EpisodeNum).ThenByDescending(i => i.PubTimestamp).ToList()
        };

        RenderFilterRows();
        RenderResultsList();
        RenderOrganizer();
    }

    private Border CreateBadge(string text, string fgKey, string bgKey, string? tooltip = null)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, fgKey);

        var badge = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(0, 0, 5, 4),
            ToolTip = tooltip,
            Child = tb
        };
        badge.SetResourceReference(Border.BackgroundProperty, bgKey);
        return badge;
    }

    private UIElement BuildResultRowElement(TorrentItem item, int rowIndex)
    {
        var isChecked = _selectedIds.Contains(item.Id);
        item.IsSelected = isChecked;
        var isEven = rowIndex % 2 == 0;
        var defaultBgKey = isEven ? "RowEvenBrush" : "RowOddBrush";
        var defaultBorderKey = isEven ? "RowEvenBorderBrush" : "RowOddBorderBrush";
        var selectedBgKey = isEven ? "RowSelectedEvenBrush" : "RowSelectedOddBrush";
        var selectedBorderKey = isEven ? "RowSelectedEvenBorderBrush" : "RowSelectedOddBorderBrush";
        var neutralBadgeBgKey = isEven ? "RowBadgeEvenBgBrush" : "RowBadgeOddBgBrush";

        var card = new Border
        {
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(11, 9, 11, 9),
            Margin = new Thickness(0, 0, 0, 7)
        };
        card.SetResourceReference(Border.BackgroundProperty, isChecked ? selectedBgKey : defaultBgKey);
        card.SetResourceReference(Border.BorderBrushProperty, isChecked ? selectedBorderKey : defaultBorderKey);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var cb = new CheckBox
        {
            Style = (Style)FindResource("ModernCheckBoxStyle"),
            IsChecked = isChecked,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 10, 0)
        };
        cb.Checked += (_, _) =>
        {
            _selectedIds.Add(item.Id);
            card.SetResourceReference(Border.BackgroundProperty, selectedBgKey);
            card.SetResourceReference(Border.BorderBrushProperty, selectedBorderKey);
            UpdateSelectionSummary();
            RenderOrganizer();
        };
        cb.Unchecked += (_, _) =>
        {
            _selectedIds.Remove(item.Id);
            card.SetResourceReference(Border.BackgroundProperty, defaultBgKey);
            card.SetResourceReference(Border.BorderBrushProperty, defaultBorderKey);
            UpdateSelectionSummary();
            RenderOrganizer();
        };
        Grid.SetColumn(cb, 0);
        grid.Children.Add(cb);

        var center = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        Grid.SetColumn(center, 1);

        var topLine = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) };
        if (item.HasEpisode)
        {
            topLine.Children.Add(CreateBadge(
                item.EpisodeDisplay,
                item.IsBatch ? "PurpleBrush" : "AccentTextBrush",
                item.IsBatch ? "PurpleSoftBrush" : "AccentSoftBrush"));
        }
        var titleTb = new TextBlock
        {
            Text = item.Title,
            FontWeight = FontWeights.Medium,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleTb.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        topLine.Children.Add(titleTb);
        center.Children.Add(topLine);

        var badges = new WrapPanel();
        if (item.HasResolution) badges.Children.Add(CreateBadge(item.Resolution, "BlueBrush", "BlueSoftBrush"));
        if (item.HasFormat) badges.Children.Add(CreateBadge(item.FormatDisplay, "GreenBrush", "GreenSoftBrush", item.FormatInferred ? "由内封/外挂标签自动推断为 MKV" : null));
        if (item.HasSubtitleLang) badges.Children.Add(CreateBadge(item.SubtitleLang, "AccentTextBrush", "AccentSoftBrush"));
        if (item.HasSubtitleType) badges.Children.Add(CreateBadge(item.SubtitleType, "PurpleBrush", "PurpleSoftBrush"));
        if (item.HasCodec) badges.Children.Add(CreateBadge(item.Codec, "TextMutedBrush", neutralBadgeBgKey));
        if (item.HasSource) badges.Children.Add(CreateBadge(item.Source, "TextMutedBrush", neutralBadgeBgKey));
        if (!string.IsNullOrWhiteSpace(item.Subgroup)) badges.Children.Add(CreateBadge(item.Subgroup, "TextMutedBrush", neutralBadgeBgKey));
        center.Children.Add(badges);
        grid.Children.Add(center);

        var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(right, 2);

        var metaTb = new TextBlock
        {
            Text = item.MetaLine,
            FontSize = 11.5,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 0, 6)
        };
        metaTb.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
        right.Children.Add(metaTb);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

        var alreadyQueued = _downloadQueue.Any(q => string.Equals(q.Id, item.Id, StringComparison.OrdinalIgnoreCase));
        var addQueueBtn = CreateIconActionButton(
            alreadyQueued ? "IconCheckCircle" : "IconPlus",
            alreadyQueued ? "已在队列" : "加入下载",
            isAccent: !alreadyQueued,
            isQueued: alreadyQueued);
        addQueueBtn.Click += (_, _) =>
        {
            var added = AddItemsToDownloadQueue(new[] { item });
            ShowToast(added > 0 ? "已添加到 PikPak 下载队列" : "该资源已在 PikPak 下载队列中");
            RenderResultsList();
        };
        actions.Children.Add(addQueueBtn);

        var copyBtn = CreateIconActionButton("IconCopy", "复制磁链", isAccent: false);
        copyBtn.Margin = new Thickness(5, 0, 0, 0);
        copyBtn.Click += (_, _) =>
        {
            if (PikPakService.TrySetClipboardText(FormatItemMagnet(item), out var clipErr))
            {
                ShowToast("已复制单条磁力链接");
            }
            else
            {
                ShowToast($"复制失败：{clipErr}");
            }
        };
        actions.Children.Add(copyBtn);

        var openMagBtn = CreateIconActionButton("IconPlayCircle", "直接打开", isAccent: false);
        openMagBtn.Margin = new Thickness(5, 0, 0, 0);
        openMagBtn.Click += (_, _) => LaunchUri(FormatItemMagnet(item));
        actions.Children.Add(openMagBtn);

        if (item.HasTorrent)
        {
            var dlBtn = CreateIconActionButton("IconDownload", "保存种子", isAccent: false);
            dlBtn.Margin = new Thickness(5, 0, 0, 0);
            dlBtn.Click += async (_, _) => await SaveTorrentFileAsync(item);
            actions.Children.Add(dlBtn);
        }

        if (item.HasEpisodeUrl)
        {
            var linkBtn = CreateIconActionButton("IconLink", "详情", isAccent: false);
            linkBtn.Margin = new Thickness(5, 0, 0, 0);
            linkBtn.Click += (_, _) => LaunchUri(item.EpisodeUrl);
            actions.Children.Add(linkBtn);
        }

        right.Children.Add(actions);
        grid.Children.Add(right);
        card.Child = grid;
        return card;
    }

    private Button CreateIconActionButton(string iconKey, string text, bool isAccent, bool isQueued = false)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var fgKey = isQueued ? "GreenBrush" : (isAccent ? "AccentTextBrush" : "TextBrush");
        var bgKey = isQueued ? "GreenSoftBrush" : (isAccent ? "AccentSoftBrush" : "BgElevatedBrush");
        var borderKey = isQueued ? "GreenBrush" : (isAccent ? "AccentBorderBrush" : "BorderBrushTheme");

        var iconPath = new System.Windows.Shapes.Path
        {
            Data = (Geometry)FindResource(iconKey),
            Stretch = Stretch.Uniform,
            Width = 11.5,
            Height = 11.5,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        iconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, fgKey);
        panel.Children.Add(iconPath);

        var labelTb = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = (isAccent || isQueued) ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        labelTb.SetResourceReference(TextBlock.ForegroundProperty, fgKey);
        panel.Children.Add(labelTb);

        var btn = new Button
        {
            Style = (Style)FindResource("SmallActionButtonStyle"),
            Content = panel,
            Padding = new Thickness(8, 4, 8, 4)
        };
        btn.SetResourceReference(Control.BackgroundProperty, bgKey);
        btn.SetResourceReference(Control.BorderBrushProperty, borderKey);
        return btn;
    }

    private void UpdateSelectionSummary()
    {
        var selectedInFiltered = _filteredItems.Count(i => _selectedIds.Contains(i.Id));
        ResultSummaryText.Text = $"共抓取 {_rawItems.Count} 条  ·  筛选后 {_filteredItems.Count} 条  ·  已勾选 {_selectedIds.Count} 条";
        SelectionHintText.Text = selectedInFiltered > 0 ? $"当前列表已选 {selectedInFiltered} 条" : "";
    }

    private void RenderResultsList()
    {
        ResultsListHost.Children.Clear();
        if (_mode == "idle")
        {
            EmptyTitleText.Text = "准备就绪";
            EmptyDescText.Text = "在上方搜索框输入番剧名字（支持中文、日文或英文），例如：葬送的芙莉莲、孤独摇滚";
            EmptyStatePanel.Visibility = Visibility.Visible;
            return;
        }

        UpdateSelectionSummary();

        if (_filteredItems.Count == 0)
        {
            EmptyTitleText.Text = _rawItems.Count == 0 ? "未找到相关磁链资源" : "当前筛选条件下无匹配结果";
            EmptyDescText.Text = _rawItems.Count == 0
                ? "请尝试简化番剧关键词，或切换为「仅 RSS 搜索」"
                : "请减少部分筛选条件，或点击「重置筛选」";
            EmptyStatePanel.Visibility = Visibility.Visible;
            return;
        }

        EmptyStatePanel.Visibility = Visibility.Collapsed;
        var viewMode = (ViewModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "list";

        if (viewMode == "group")
        {
            foreach (var grp in _filteredItems.GroupBy(i => string.IsNullOrWhiteSpace(i.Subgroup) ? "未知字幕组" : i.Subgroup))
            {
                var header = new Border
                {
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(11, 7, 11, 7),
                    Margin = new Thickness(0, 4, 0, 6)
                };
                header.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
                header.SetResourceReference(Border.BorderBrushProperty, "BorderBrushTheme");

                var hg = new Grid();
                var groupTitleTb = new TextBlock { Text = grp.Key, FontWeight = FontWeights.Bold, FontSize = 13 };
                groupTitleTb.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                hg.Children.Add(groupTitleTb);

                var groupCountTb = new TextBlock
                {
                    Text = $"{grp.Count()} 条资源",
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                groupCountTb.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
                hg.Children.Add(groupCountTb);
                header.Child = hg;
                ResultsListHost.Children.Add(header);

                var rowIdx = 0;
                foreach (var item in grp)
                {
                    ResultsListHost.Children.Add(BuildResultRowElement(item, rowIdx++));
                }
            }
        }
        else
        {
            for (var i = 0; i < _filteredItems.Count; i++)
            {
                ResultsListHost.Children.Add(BuildResultRowElement(_filteredItems[i], i));
            }
        }
    }

    private string FormatItemMagnet(TorrentItem item) =>
        TorrentMetadataParser.BuildMagnetLink(
            item.Magnet,
            item.InfoHash,
            item.Title,
            compact: CompactMagnetCheck.IsChecked == true,
            includeTrackers: IncludeTrackersCheck.IsChecked == true);

    private (List<TorrentItem> Items, bool IsSelection) GetOrganizerTargetItems()
    {
        var checkedItems = _filteredItems.Where(i => _selectedIds.Contains(i.Id)).ToList();
        return checkedItems.Count > 0 ? (checkedItems, true) : (_filteredItems, false);
    }

    private void RenderOrganizer()
    {
        if (OrganizerScopeText == null || MagnetOutputBox == null) return;
        var (items, isSelection) = GetOrganizerTargetItems();
        OrganizerScopeText.Text = isSelection ? $"已勾选 {items.Count} 条" : $"当前筛选 {items.Count} 条";

        if (items.Count == 0)
        {
            MagnetOutputBox.Text = "";
            return;
        }

        if (ModeTitledRadio.IsChecked == true)
        {
            MagnetOutputBox.Text = string.Join("\r\n\r\n", items.Select(item =>
            {
                var ep = item.HasEpisode ? $"[{item.EpisodeDisplay}] " : "";
                var sz = !string.IsNullOrWhiteSpace(item.Size) ? $" ({item.Size})" : "";
                return $"# {ep}{item.Title}{sz}\r\n{FormatItemMagnet(item)}";
            }));
        }
        else if (ModeGroupedRadio.IsChecked == true)
        {
            var sections = items
                .GroupBy(i => string.IsNullOrWhiteSpace(i.Subgroup) ? "未知字幕组" : i.Subgroup)
                .Select(g =>
                {
                    var lines = new List<string> { $"=== {g.Key} ({g.Count()} 条) ===" };
                    foreach (var item in g)
                    {
                        var ep = item.HasEpisode ? $"[{item.EpisodeDisplay}] " : "";
                        var sz = !string.IsNullOrWhiteSpace(item.Size) ? $" ({item.Size})" : "";
                        lines.Add($"# {ep}{item.Title}{sz}");
                        lines.Add(FormatItemMagnet(item));
                    }
                    return string.Join("\r\n", lines);
                });
            MagnetOutputBox.Text = string.Join("\r\n\r\n", sections);
        }
        else
        {
            MagnetOutputBox.Text = string.Join("\r\n", items.Select(FormatItemMagnet));
        }
    }

    private async Task SaveTorrentFileAsync(TorrentItem item)
    {
        try
        {
            var bytes = await _mikanService.DownloadTorrentBytesAsync(item.TorrentUrl);
            var safeTitle = string.Concat(item.Title.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            if (safeTitle.Length > 80) safeTitle = safeTitle[..80];

            var dlg = new SaveFileDialog
            {
                Filter = "BitTorrent 种子文件 (*.torrent)|*.torrent",
                FileName = $"{safeTitle}.torrent"
            };
            if (dlg.ShowDialog(this) == true)
            {
                await File.WriteAllBytesAsync(dlg.FileName, bytes);
                ShowToast("种子文件保存成功");
            }
        }
        catch (Exception ex)
        {
            ShowToast($"保存种子失败：{ex.Message}");
        }
    }

    private void LaunchUri(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowToast($"无法打开链接：{ex.Message}");
        }
    }

    private string SafeExportBaseName()
    {
        var name = string.IsNullOrWhiteSpace(_activeBangumiTitle) ? _currentQuery : _activeBangumiTitle;
        if (string.IsNullOrWhiteSpace(name)) name = "mikan-magnets";
        return string.Concat(name.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
    }

    // UI Event Handlers
    private async void SearchBtn_Click(object sender, RoutedEventArgs e) => await PerformSearchAsync(SearchInputBox.Text);

    private async void SearchInputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            await PerformSearchAsync(SearchInputBox.Text);
        }
    }

    private void SearchInputBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var hasText = !string.IsNullOrEmpty(SearchInputBox.Text);
        SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        ClearSearchBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ClearSearchBtn_Click(object sender, RoutedEventArgs e)
    {
        SearchInputBox.Text = "";
        SearchInputBox.Focus();
    }

    private void ClearHistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        CaptureWindowLayout();
        _config.SearchHistory.Clear();
        _config = _configService.Save(_config);
        RenderHistoryBar();
    }

    private async void BangumiCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id && !string.IsNullOrEmpty(id))
        {
            _bangumiOriginTab = "search";
            await LoadBangumiDetailAsync(id);
        }
    }

    private async void BackToSearchBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_bangumiOriginTab is "recommend" or "favorites")
        {
            SwitchMainTab(_bangumiOriginTab);
            return;
        }
        if (!string.IsNullOrWhiteSpace(_currentQuery))
        {
            await PerformSearchAsync(_currentQuery);
        }
    }

    private void ResetAllFilters()
    {
        foreach (var set in _selectedFilters.Values) set.Clear();
        _showAllSubgroups = false;
        _suppressFilterEvents = true;
        try
        {
            if (!string.IsNullOrEmpty(IncludeKwBox.Text)) IncludeKwBox.Text = "";
            if (!string.IsNullOrEmpty(ExcludeKwBox.Text)) ExcludeKwBox.Text = "";
        }
        finally
        {
            _suppressFilterEvents = false;
        }
    }

    private void PresetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string preset) return;
        ResetAllFilters();

        if (preset == "1080p-mkv-zh")
        {
            _selectedFilters["resolution"].Add("1080p");
            _selectedFilters["format"].Add("MKV");
            _selectedFilters["subtitleLang"].Add("简中");
            _selectedFilters["subtitleLang"].Add("简繁");
        }
        else if (preset == "1080p-soft-zh")
        {
            _selectedFilters["resolution"].Add("1080p");
            _selectedFilters["subtitleLang"].Add("简繁");
            _selectedFilters["subtitleLang"].Add("简中");
            _selectedFilters["subtitleType"].Add("内封");
        }
        else if (preset == "1080p-sc")
        {
            _selectedFilters["resolution"].Add("1080p");
            _selectedFilters["subtitleLang"].Add("简中");
        }
        else if (preset == "batch-only")
        {
            _selectedFilters["batchMode"].Add("合集");
        }

        ApplyFiltersAndSort();
    }

    private void KeywordBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressFilterEvents) return;
        ApplyFiltersAndSort();
    }
    private void SortCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) ApplyFiltersAndSort();
    }
    private void ViewModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RenderResultsList();
    }

    private void SelectAllBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _filteredItems) _selectedIds.Add(item.Id);
        RenderResultsList();
        RenderOrganizer();
    }

    private void SmartDedupBtn_Click(object sender, RoutedEventArgs e)
    {
        var seenEps = new HashSet<string>(StringComparer.Ordinal);
        var added = 0;
        foreach (var item in _filteredItems)
        {
            var epKey = item.IsBatch ? $"batch:{item.Episode}" : (!string.IsNullOrEmpty(item.Episode) ? item.Episode : $"uniq:{item.Id}");
            if (seenEps.Add(epKey))
            {
                _selectedIds.Add(item.Id);
                added++;
            }
        }
        RenderResultsList();
        RenderOrganizer();
        ShowToast($"已按集数去重勾选 {added} 条");
    }

    private void InvertSelBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _filteredItems)
        {
            if (!_selectedIds.Remove(item.Id)) _selectedIds.Add(item.Id);
        }
        RenderResultsList();
        RenderOrganizer();
    }

    private void ClearSelBtn_Click(object sender, RoutedEventArgs e)
    {
        _selectedIds.Clear();
        RenderResultsList();
        RenderOrganizer();
    }

    private void OutputMode_Changed(object sender, RoutedEventArgs e) => RenderOrganizer();

    private void MagnetOption_Changed(object sender, RoutedEventArgs e)
    {
        RenderResultsList();
        RenderOrganizer();
    }

    private void CopyAllBtn_Click(object sender, RoutedEventArgs e)
    {
        var text = MagnetOutputBox.Text;
        if (string.IsNullOrEmpty(text))
        {
            ShowToast("没有可复制的磁力链接");
            return;
        }
        if (PikPakService.TrySetClipboardText(text, out var clipErr))
        {
            var (items, _) = GetOrganizerTargetItems();
            ShowToast($"已复制 {items.Count} 条磁力链接到剪贴板");
        }
        else
        {
            ShowToast($"复制失败：{clipErr}");
        }
    }

    private void ExportTxtBtn_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(MagnetOutputBox.Text)) { ShowToast("没有可导出的磁链"); return; }
        var dlg = new SaveFileDialog { Filter = "文本文件 (*.txt)|*.txt", FileName = $"{SafeExportBaseName()}.txt" };
        if (dlg.ShowDialog(this) == true)
        {
            File.WriteAllText(dlg.FileName, MagnetOutputBox.Text, new UTF8Encoding(false));
            ShowToast("已导出 TXT 文件");
        }
    }

    private void ExportCsvBtn_Click(object sender, RoutedEventArgs e)
    {
        var (items, _) = GetOrganizerTargetItems();
        if (items.Count == 0) { ShowToast("没有可导出的磁链"); return; }
        var dlg = new SaveFileDialog { Filter = "CSV 表格 (*.csv)|*.csv", FileName = $"{SafeExportBaseName()}.csv" };
        if (dlg.ShowDialog(this) == true)
        {
            static string Csv(string? v) => $"\"{(v ?? "").Replace("\"", "\"\"")}\"";
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", new[] { "集数", "合集", "字幕组", "分辨率", "封装格式", "字幕语言", "字幕类型", "编码", "片源", "大小", "发布时间", "标题", "磁力链接" }.Select(Csv)));
            foreach (var item in items)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    item.Episode, item.IsBatch ? "是" : "否", item.Subgroup, item.Resolution,
                    item.Format, item.SubtitleLang, item.subtitleTypeOrEmpty(), item.Codec,
                    item.Source, item.Size, item.PubDate, item.Title, FormatItemMagnet(item)
                }.Select(Csv)));
            }
            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            ShowToast("已导出 CSV 文件");
        }
    }

    private void ExportJsonBtn_Click(object sender, RoutedEventArgs e)
    {
        var (items, _) = GetOrganizerTargetItems();
        if (items.Count == 0) { ShowToast("没有可导出的磁链"); return; }
        var dlg = new SaveFileDialog { Filter = "JSON 文件 (*.json)|*.json", FileName = $"{SafeExportBaseName()}.json" };
        if (dlg.ShowDialog(this) == true)
        {
            var data = items.Select(i => new
            {
                i.Episode,
                i.IsBatch,
                i.Subgroup,
                i.Resolution,
                i.Format,
                i.SubtitleLang,
                i.SubtitleType,
                i.Codec,
                i.Source,
                i.Size,
                i.PubDate,
                i.Title,
                Magnet = FormatItemMagnet(i)
            });
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            ShowToast("已导出 JSON 文件");
        }
    }

    private void ThemeToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        CaptureWindowLayout();
        _config.Theme = string.Equals(_config.Theme, "Light", StringComparison.OrdinalIgnoreCase) ? "Dark" : "Light";
        _config = _configService.Save(_config);
        ApplyCurrentTheme();
    }

    private void SettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        CaptureWindowLayout();
        var oldBase = _config.BaseUrl;
        var oldProxyMode = _config.ProxyMode;
        var oldProxyUrl = _config.ProxyUrl;
        var win = new SettingsWindow(_config) { Owner = this };
        if (win.ShowDialog() == true && win.SavedConfig != null)
        {
            _config = _configService.Save(win.SavedConfig);
            _mikanService.UpdateConfig(_config);
            if (!string.Equals(oldBase, _config.BaseUrl, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(oldProxyMode, _config.ProxyMode, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(oldProxyUrl, _config.ProxyUrl, StringComparison.OrdinalIgnoreCase))
            {
                _seasonCache.Clear();
                _hasLoadedRecommendOnce = false;
            }
            SyncAllVisibleFavoriteStates();
            RefreshFavoritesCollection();
            UpdateQueueSummary();
            ShowToast("网络与下载器设置已保存");
        }
    }

    private int AddItemsToDownloadQueue(IEnumerable<TorrentItem> items)
    {
        var added = 0;
        var animeName = !string.IsNullOrWhiteSpace(_activeBangumiTitle) ? _activeBangumiTitle : _currentQuery;
        foreach (var item in items)
        {
            if (_downloadQueue.Any(q => string.Equals(q.Id, item.Id, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }
            _downloadQueue.Add(new DownloadTaskItem
            {
                Id = item.Id,
                InfoHash = item.InfoHash,
                Title = item.Title,
                EpisodeDisplay = item.EpisodeDisplay,
                Size = item.Size,
                Magnet = FormatItemMagnet(item),
                AnimeFolderName = animeName,
                IsChecked = true,
                Status = "待下载"
            });
            added++;
        }
        UpdateQueueSummary();
        return added;
    }

    private void UpdateQueueSummary()
    {
        if (QueueCountText == null || DownloadPikPakBtnText == null) return;
        var total = _downloadQueue.Count;
        var checkedCount = _downloadQueue.Count(q => q.IsChecked);
        var isRunning = _pikPakCts != null;
        QueueCountText.Text = $"共 {total} 项";
        QueueEmptyText.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!isRunning)
        {
            DownloadPikPakBtnText.Text = $"推送到 PikPak 并自动下载 ({checkedCount})";
        }
        DownloadPikPakBtn.IsEnabled = !isRunning && checkedCount > 0;
        CancelPikPakBtn.Visibility = isRunning ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenPikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        var res = PikPakService.OpenPikPakClient(_config.PikPakExePath);
        ShowToast(res.Message);
    }

    private void CancelPikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        _pikPakCts?.Cancel();
        ShowToast("正在停止 PikPak 下载任务...");
    }

    private void AddCheckedToQueueBtn_Click(object sender, RoutedEventArgs e)
    {
        var checkedItems = _filteredItems.Where(i => _selectedIds.Contains(i.Id)).ToList();
        if (checkedItems.Count == 0)
        {
            ShowToast("请先勾选左侧列表中的资源");
            return;
        }
        var added = AddItemsToDownloadQueue(checkedItems);
        RenderResultsList();
        ShowToast(added > 0 ? $"已将 {added} 条资源加入 PikPak 下载队列" : "所选资源均已在下载队列中");
    }

    private void QueueSelectAllBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var q in _downloadQueue) q.IsChecked = true;
        UpdateQueueSummary();
    }

    private void QueueInvertSelBtn_Click(object sender, RoutedEventArgs e)
    {
        foreach (var q in _downloadQueue) q.IsChecked = !q.IsChecked;
        UpdateQueueSummary();
    }

    private void QueueRemoveSelectedBtn_Click(object sender, RoutedEventArgs e)
    {
        var toRemove = _downloadQueue.Where(q => q.IsChecked).ToList();
        foreach (var q in toRemove) _downloadQueue.Remove(q);
        UpdateQueueSummary();
        RenderResultsList();
    }

    private void QueueClearBtn_Click(object sender, RoutedEventArgs e)
    {
        _downloadQueue.Clear();
        UpdateQueueSummary();
        RenderResultsList();
    }

    private void RemoveQueueItemBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string id)
        {
            var found = _downloadQueue.FirstOrDefault(q => string.Equals(q.Id, id, StringComparison.OrdinalIgnoreCase));
            if (found != null)
            {
                _downloadQueue.Remove(found);
                UpdateQueueSummary();
                RenderResultsList();
            }
        }
    }

    private void QueueItemCheck_Changed(object sender, RoutedEventArgs e) => UpdateQueueSummary();

    private async void DownloadPikPakBtn_Click(object sender, RoutedEventArgs e)
    {
        var targets = _downloadQueue.Where(q => q.IsChecked).ToList();
        try
        {
            if (targets.Count == 0)
            {
                ShowToast("请先勾选下载队列中的任务");
                return;
            }

            // Validate magnets for silent background submission (never write magnets to clipboard so PikPak won't popup)
            var magnetPayload = PikPakService.BuildBackgroundMagnetPayload(targets);
            if (string.IsNullOrWhiteSpace(magnetPayload))
            {
                ShowToast("所选任务没有有效的磁力链接");
                return;
            }

            _pikPakCts?.Cancel();
            _pikPakCts?.Dispose();
            _pikPakCts = new CancellationTokenSource();
            var ct = _pikPakCts.Token;

            var batchStartTime = DateTime.Now;
            UpdateQueueSummary();
            foreach (var task in targets)
            {
                task.IsActive = true;
                task.Progress = 5;
            }

            var res = await Task.Run(() => PikPakService.ExecuteBatchCloudAndDeviceDownloadAsync(
                targets,
                _config,
                globalMsg =>
                {
                    if (!Dispatcher.HasShutdownStarted)
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            DownloadPikPakBtnText.Text = globalMsg;
                        });
                    }
                },
                (task, statusText, pct, detail) =>
                {
                    if (!Dispatcher.HasShutdownStarted)
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            task.Status = statusText;
                            task.Progress = pct;
                            if (!string.IsNullOrEmpty(detail))
                            {
                                task.StatusDetail = detail;
                            }
                        });
                    }
                },
                ct), ct);

            foreach (var task in targets)
            {
                task.IsActive = false;
            }

            if (res.NeedsAccessibilityRestart)
            {
                var answer = MessageBox.Show(
                    "磁链已成功提交到 PikPak 云下载！\n当前运行的 PikPak 未启用界面元素识别，无法自动进入 My Pack 点击「下载到设备」。\n\n是否立即以自动识别模式重启 PikPak，并继续自动将本次番剧下载到设备？",
                    "蜜柑磁链助手",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (answer == MessageBoxResult.Yes)
                {
                    foreach (var task in targets)
                    {
                        task.IsActive = true;
                        task.Status = "正在重启 PikPak...";
                        task.Progress = 70;
                    }

                    var contRes = await Task.Run(() => PikPakService.ContinueDeviceDownloadAfterRestartAsync(
                        targets,
                        _config,
                        globalMsg =>
                        {
                            if (!Dispatcher.HasShutdownStarted)
                            {
                                Dispatcher.BeginInvoke(() =>
                                {
                                    DownloadPikPakBtnText.Text = globalMsg;
                                });
                            }
                        },
                        (task, statusText, pct, detail) =>
                        {
                            if (!Dispatcher.HasShutdownStarted)
                            {
                                Dispatcher.BeginInvoke(() =>
                                {
                                    task.Status = statusText;
                                    task.Progress = pct;
                                    if (!string.IsNullOrEmpty(detail))
                                    {
                                        task.StatusDetail = detail;
                                    }
                                });
                            }
                        },
                        ct,
                        batchStartTime), ct);

                    foreach (var task in targets)
                    {
                        task.IsActive = false;
                    }
                    ShowToast(contRes.Summary);
                    return;
                }
            }

            ShowToast(res.Summary);
        }
        catch (OperationCanceledException)
        {
            foreach (var task in targets)
            {
                task.IsActive = false;
            }
            ShowToast("已停止自动操作");
        }
        catch (Exception ex)
        {
            foreach (var task in targets)
            {
                task.IsActive = false;
            }
            ShowToast($"执行失败：{ex.Message}");
        }
        finally
        {
            _pikPakCts?.Dispose();
            _pikPakCts = null;
            UpdateQueueSummary();
        }
    }

    private void BangumiCardsScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Shift)
        {
            BangumiCardsScroller.ScrollToHorizontalOffset(BangumiCardsScroller.HorizontalOffset - e.Delta);
            e.Handled = true;
            return;
        }

        MainPageScroller.ScrollToVerticalOffset(MainPageScroller.VerticalOffset - e.Delta);
        e.Handled = true;
    }

    public static double ComputeStickyVerticalOffset(
        double workspaceTopInViewport,
        double workspaceHeight,
        double viewportHeight,
        double panelHeight)
    {
        if (workspaceHeight <= 0 || viewportHeight <= 0 || panelHeight <= 0) return 0;
        var desiredTopInViewport = Math.Max(8.0, (viewportHeight - panelHeight) / 2.0);
        var desiredY = desiredTopInViewport - workspaceTopInViewport;
        var maxY = Math.Max(0.0, workspaceHeight - panelHeight);
        return Math.Clamp(desiredY, 0.0, maxY);
    }

    private void UpdateRightStickyPosition()
    {
        if (!IsLoaded || MainPageScroller == null || WorkspaceGrid == null || RightStickyHost == null || RightStickyTransform == null)
        {
            return;
        }

        try
        {
            var viewportH = MainPageScroller.ViewportHeight;
            var hostH = RightStickyHost.ActualHeight;
            var wsH = WorkspaceGrid.ActualHeight;
            var wsTopInViewport = WorkspaceGrid.TranslatePoint(new Point(0, 0), MainPageScroller).Y;
            RightStickyTransform.Y = ComputeStickyVerticalOffset(wsTopInViewport, wsH, viewportH, hostH);
        }
        catch
        {
            // Ignore transient visual-tree errors before layout settles
        }
    }

    private void MainPageScroller_ScrollChanged(object sender, ScrollChangedEventArgs e) =>
        UpdateRightStickyPosition();

    private void MainPageScroller_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (MainPageScroller != null && RightStickyHost != null && MainPageScroller.ViewportHeight > 100)
        {
            RightStickyHost.MaxHeight = Math.Max(320.0, MainPageScroller.ViewportHeight - 16.0);
        }
        UpdateRightStickyPosition();
    }

    private void StickyLayoutAnchor_SizeChanged(object sender, SizeChangedEventArgs e) =>
        UpdateRightStickyPosition();

    private void RightStickyHost_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var src = e.OriginalSource as DependencyObject;
        while (src != null && !ReferenceEquals(src, RightStickyHost))
        {
            if (src is ScrollViewer innerSv && innerSv.ScrollableHeight > 0)
            {
                var canScrollUp = e.Delta > 0 && innerSv.VerticalOffset > 0.5;
                var canScrollDown = e.Delta < 0 && innerSv.VerticalOffset < innerSv.ScrollableHeight - 0.5;
                if (canScrollUp || canScrollDown)
                {
                    return;
                }
            }
            src = VisualTreeHelper.GetParent(src);
        }

        if (RightStickyHost.ScrollableHeight > 0)
        {
            var canHostUp = e.Delta > 0 && RightStickyHost.VerticalOffset > 0.5;
            var canHostDown = e.Delta < 0 && RightStickyHost.VerticalOffset < RightStickyHost.ScrollableHeight - 0.5;
            if (canHostUp || canHostDown)
            {
                return;
            }
        }

        MainPageScroller.ScrollToVerticalOffset(MainPageScroller.VerticalOffset - e.Delta);
        e.Handled = true;
    }

    private bool _isSwitchingNavTab;

    private static string SeasonDisplayName(string season) => season switch
    {
        "冬" => "冬季番组",
        "春" => "春季番组",
        "夏" => "夏季番组",
        _ => "秋季番组"
    };

    private void InitializeSeasonPicker()
    {
        _isInitializingSeasonUi = true;
        try
        {
            var (defYear, defSeason) = MikanParser.GetDefaultSeason(DateTime.Now);
            var maxYear = Math.Max(defYear, 2026);
            RecommendYearCombo.Items.Clear();
            for (var y = maxYear; y >= 2012; y--)
            {
                RecommendYearCombo.Items.Add(y);
            }

            _selectedYear = defYear;
            _selectedSeason = defSeason;
            RecommendYearCombo.SelectedItem = defYear;
            SelectSeasonRadio(defSeason);
            RecommendSeasonTitle.Text = $"{_selectedYear} {SeasonDisplayName(_selectedSeason)}";
        }
        finally
        {
            _isInitializingSeasonUi = false;
        }
    }

    private void SelectSeasonRadio(string season)
    {
        SeasonWinterRadio.IsChecked = season == "冬";
        SeasonSpringRadio.IsChecked = season == "春";
        SeasonSummerRadio.IsChecked = season == "夏";
        SeasonAutumnRadio.IsChecked = season == "秋";
    }

    private void NavTab_Checked(object sender, RoutedEventArgs e)
    {
        if (_isSwitchingNavTab || SearchHeaderPanel == null || MainPageScroller == null ||
            RecommendPageScroller == null || FavoritesPageScroller == null)
        {
            return;
        }
        if (sender is RadioButton rb && rb.Tag is string tab)
        {
            SwitchMainTab(tab);
        }
    }

    private void SwitchMainTab(string tab)
    {
        _activeNavTab = tab;
        _isSwitchingNavTab = true;
        try
        {
            NavSearchTab.IsChecked = tab == "search";
            NavRecommendTab.IsChecked = tab == "recommend";
            NavFavoritesTab.IsChecked = tab == "favorites";
        }
        finally
        {
            _isSwitchingNavTab = false;
        }

        SearchHeaderPanel.Visibility = tab == "search" ? Visibility.Visible : Visibility.Collapsed;
        MainPageScroller.Visibility = tab == "search" ? Visibility.Visible : Visibility.Collapsed;
        RecommendPageScroller.Visibility = tab == "recommend" ? Visibility.Visible : Visibility.Collapsed;
        FavoritesPageScroller.Visibility = tab == "favorites" ? Visibility.Visible : Visibility.Collapsed;

        if (tab == "recommend" && !_hasLoadedRecommendOnce)
        {
            _ = LoadRecommendSeasonAsync(_selectedYear, _selectedSeason, forceRefresh: false);
        }
        else if (tab == "favorites")
        {
            RefreshFavoritesCollection();
        }
        else if (tab == "search")
        {
            UpdateRightStickyPosition();
        }
    }

    private void ShowRecommendStatus(string kind, string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            RecommendStatusBanner.Visibility = Visibility.Collapsed;
            return;
        }

        RecommendStatusText.Text = message;
        if (kind == "error")
        {
            RecommendStatusBanner.SetResourceReference(Border.BackgroundProperty, "RoseSoftBrush");
            RecommendStatusBanner.SetResourceReference(Border.BorderBrushProperty, "RoseBrush");
            RecommendStatusText.SetResourceReference(TextBlock.ForegroundProperty, "RoseBrush");
            RecommendStatusIcon.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "RoseBrush");
        }
        else if (kind == "warning")
        {
            RecommendStatusBanner.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
            RecommendStatusBanner.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            RecommendStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            RecommendStatusIcon.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "AccentBrush");
        }
        else
        {
            RecommendStatusBanner.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
            RecommendStatusBanner.SetResourceReference(Border.BorderBrushProperty, "BorderBrushTheme");
            RecommendStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            RecommendStatusIcon.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "AccentBrush");
        }
        RecommendStatusBanner.Visibility = Visibility.Visible;
    }

    private async Task LoadRecommendSeasonAsync(int year, string season, bool forceRefresh)
    {
        _recommendCts?.Cancel();
        _recommendCts?.Dispose();
        _recommendCts = new CancellationTokenSource();
        var ct = _recommendCts.Token;

        _selectedYear = year;
        _selectedSeason = season;
        var cacheKey = $"{year}-{season}";
        RecommendSeasonTitle.Text = $"{year} {SeasonDisplayName(season)}";
        ShowRecommendStatus("", null);

        if (!forceRefresh && _seasonCache.TryGetValue(cacheKey, out var cachedCards))
        {
            _hasLoadedRecommendOnce = true;
            _currentSeasonAllCards = cachedCards;
            SyncFavoriteFlags(cachedCards);
            ApplyRecommendFilter();
            var missingCovers = cachedCards.Where(c => c.CoverImage == null && !string.IsNullOrWhiteSpace(c.CoverUrl)).ToList();
            if (missingCovers.Count > 0)
            {
                _ = LoadBangumiCoversAsync(missingCovers, ct);
            }
            return;
        }

        RecommendRefreshBtn.IsEnabled = false;
        _recommendCards.Clear();
        RecommendCountText.Text = "正在抓取...";
        RecommendEmptyTitle.Text = $"正在抓取 {year} {SeasonDisplayName(season)}...";
        RecommendEmptyDesc.Text = "已自动合并星期排表并按番剧去重，请稍候";
        RecommendEmptyPanel.Visibility = Visibility.Visible;

        try
        {
            var res = await _mikanService.GetSeasonBangumisAsync(year, season, ct);
            _hasLoadedRecommendOnce = true;
            SyncFavoriteFlags(res.Bangumis);
            _seasonCache[cacheKey] = res.Bangumis;
            _currentSeasonAllCards = res.Bangumis;

            if (res.Warnings.Count > 0)
            {
                ShowRecommendStatus("warning", string.Join("；", res.Warnings));
            }

            ApplyRecommendFilter();
            _ = LoadBangumiCoversAsync(res.Bangumis.ToList(), ct);
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer season switch
        }
        catch (Exception ex)
        {
            _currentSeasonAllCards = new List<BangumiCard>();
            _recommendCards.Clear();
            RecommendCountText.Text = "加载失败";
            RecommendEmptyTitle.Text = "季度番组抓取失败";
            RecommendEmptyDesc.Text = "可在右上角「网络设置」切换镜像站 (mikanime.tv) 或检查代理设置后重试";
            RecommendEmptyPanel.Visibility = Visibility.Visible;
            ShowRecommendStatus("error", $"获取 {year} {SeasonDisplayName(season)} 失败：{ex.Message}");
        }
        finally
        {
            RecommendRefreshBtn.IsEnabled = true;
        }
    }

    private void ApplyRecommendFilter()
    {
        var query = (RecommendFilterBox.Text ?? "").Trim();
        RecommendFilterPlaceholder.Visibility = string.IsNullOrEmpty(RecommendFilterBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;

        IEnumerable<BangumiCard> source = _currentSeasonAllCards;
        if (!string.IsNullOrEmpty(query))
        {
            source = source.Where(c => c.Title.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var list = source.ToList();
        _recommendCards.Clear();
        foreach (var card in list)
        {
            _recommendCards.Add(card);
        }

        if (_currentSeasonAllCards.Count == 0)
        {
            RecommendCountText.Text = "共 0 部";
            RecommendEmptyTitle.Text = "该季度暂无可展示的番剧";
            RecommendEmptyDesc.Text = "可切换其他年份或季度试试";
            RecommendEmptyPanel.Visibility = Visibility.Visible;
        }
        else if (list.Count == 0)
        {
            RecommendCountText.Text = $"筛选后 0 / 共 {_currentSeasonAllCards.Count} 部";
            RecommendEmptyTitle.Text = "当前季度中没有匹配关键词的番剧";
            RecommendEmptyDesc.Text = "请清空筛选关键词或切换其他季度";
            RecommendEmptyPanel.Visibility = Visibility.Visible;
        }
        else
        {
            RecommendCountText.Text = string.IsNullOrEmpty(query)
                ? $"共 {list.Count} 部"
                : $"筛选 {list.Count} / 共 {_currentSeasonAllCards.Count} 部";
            RecommendEmptyPanel.Visibility = Visibility.Collapsed;
        }
    }

    private async void RecommendYearCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingSeasonUi || !IsLoaded) return;
        if (RecommendYearCombo.SelectedItem is int yr && yr != _selectedYear)
        {
            await LoadRecommendSeasonAsync(yr, _selectedSeason, forceRefresh: false);
        }
    }

    private async void SeasonPill_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializingSeasonUi || !IsLoaded) return;
        if (sender is RadioButton rb && rb.Tag is string season && !string.Equals(season, _selectedSeason, StringComparison.Ordinal))
        {
            await LoadRecommendSeasonAsync(_selectedYear, season, forceRefresh: false);
        }
    }

    private async void RecommendRefreshBtn_Click(object sender, RoutedEventArgs e)
    {
        await LoadRecommendSeasonAsync(_selectedYear, _selectedSeason, forceRefresh: true);
    }

    private void RecommendFilterBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyRecommendFilter();

    private bool IsBangumiFavorited(string? bangumiId)
    {
        if (string.IsNullOrWhiteSpace(bangumiId)) return false;
        return _config.FavoriteBangumis.Any(f => string.Equals(f.Id, bangumiId, StringComparison.Ordinal));
    }

    private void SyncFavoriteFlags(IEnumerable<BangumiCard> cards)
    {
        var favIds = _config.FavoriteBangumis.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var card in cards)
        {
            card.IsFavorite = favIds.Contains(card.Id);
        }
    }

    private void SyncAllVisibleFavoriteStates()
    {
        var favIds = _config.FavoriteBangumis.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var c in _bangumiCards) c.IsFavorite = favIds.Contains(c.Id);
        foreach (var c in _recommendCards) c.IsFavorite = favIds.Contains(c.Id);
        foreach (var c in _currentSeasonAllCards) c.IsFavorite = favIds.Contains(c.Id);
        foreach (var list in _seasonCache.Values)
        {
            foreach (var c in list) c.IsFavorite = favIds.Contains(c.Id);
        }
        if (_activeBangumiCard != null)
        {
            _activeBangumiCard.IsFavorite = favIds.Contains(_activeBangumiCard.Id);
        }
        UpdateDetailFavoriteButtonUi();
    }

    private void UpdateDetailFavoriteButtonUi()
    {
        if (DetailFavIconPath == null || DetailFavText == null) return;
        var isFav = IsBangumiFavorited(_activeBangumiId);
        DetailFavIconPath.Data = (Geometry)FindResource(isFav ? "IconStarFilled" : "IconStarOutline");
        if (isFav)
        {
            var gold = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
            gold.Freeze();
            DetailFavIconPath.Fill = gold;
            DetailFavText.Text = "已收藏";
        }
        else
        {
            DetailFavIconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "TextBrush");
            DetailFavText.Text = "收藏番剧";
        }
    }

    private void RefreshFavoritesCollection()
    {
        var total = _config.FavoriteBangumis.Count;
        NavFavoritesLabel.Text = total > 0 ? $"收藏 ({total})" : "收藏";

        var query = (FavoritesFilterBox?.Text ?? "").Trim();
        if (FavoritesFilterPlaceholder != null)
        {
            FavoritesFilterPlaceholder.Visibility = string.IsNullOrEmpty(FavoritesFilterBox?.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        var filtered = string.IsNullOrEmpty(query)
            ? _config.FavoriteBangumis
            : _config.FavoriteBangumis.Where(f => f.Title.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        _favoriteCards.Clear();
        var needCovers = new List<BangumiCard>();
        foreach (var fav in filtered)
        {
            var existingCover = _currentSeasonAllCards.FirstOrDefault(c => c.Id == fav.Id && c.CoverImage != null)?.CoverImage
                ?? _bangumiCards.FirstOrDefault(c => c.Id == fav.Id && c.CoverImage != null)?.CoverImage
                ?? _seasonCache.Values.SelectMany(v => v).FirstOrDefault(c => c.Id == fav.Id && c.CoverImage != null)?.CoverImage;

            var card = new BangumiCard
            {
                Id = fav.Id,
                Title = fav.Title,
                CoverPath = fav.CoverPath,
                CoverUrl = fav.CoverUrl,
                PageUrl = string.IsNullOrWhiteSpace(fav.PageUrl) ? $"{_config.BaseUrl}/Home/Bangumi/{fav.Id}" : fav.PageUrl,
                UpdateText = !string.IsNullOrWhiteSpace(fav.SeasonLabel)
                    ? (!string.IsNullOrWhiteSpace(fav.UpdateText) ? $"{fav.SeasonLabel} · {fav.UpdateText}" : fav.SeasonLabel)
                    : fav.UpdateText,
                SeasonLabel = fav.SeasonLabel,
                CoverImage = existingCover,
                IsCoverLoading = existingCover == null,
                IsFavorite = true
            };
            _favoriteCards.Add(card);
            if (card.CoverImage == null && !string.IsNullOrWhiteSpace(card.CoverUrl))
            {
                needCovers.Add(card);
            }
        }

        if (FavoritesCountText != null)
        {
            FavoritesCountText.Text = string.IsNullOrEmpty(query)
                ? $"共 {total} 部"
                : $"筛选 {_favoriteCards.Count} / 共 {total} 部";
        }

        if (FavoritesEmptyPanel != null)
        {
            if (total == 0)
            {
                FavoritesEmptyTitle.Text = "暂无收藏番剧";
                FavoritesEmptyDesc.Text = "可在「推荐」海报页或搜索详情页点击右上角星标加入收藏";
                FavoritesEmptyPanel.Visibility = Visibility.Visible;
            }
            else if (_favoriteCards.Count == 0)
            {
                FavoritesEmptyTitle.Text = "没有匹配筛选关键词的收藏番剧";
                FavoritesEmptyDesc.Text = "请修改或清空筛选条件";
                FavoritesEmptyPanel.Visibility = Visibility.Visible;
            }
            else
            {
                FavoritesEmptyPanel.Visibility = Visibility.Collapsed;
            }
        }

        if (needCovers.Count > 0)
        {
            _favoritesCoverCts?.Cancel();
            _favoritesCoverCts?.Dispose();
            _favoritesCoverCts = new CancellationTokenSource();
            _ = LoadBangumiCoversAsync(needCovers, _favoritesCoverCts.Token);
        }
    }

    private void ToggleFavorite(BangumiCard card)
    {
        if (string.IsNullOrWhiteSpace(card.Id)) return;

        CaptureWindowLayout();
        var list = _config.FavoriteBangumis.Select(f => f.Clone()).ToList();
        var idx = list.FindIndex(f => string.Equals(f.Id, card.Id, StringComparison.Ordinal));
        bool added;
        if (idx >= 0)
        {
            list.RemoveAt(idx);
            added = false;
        }
        else
        {
            list.Insert(0, new FavoriteBangumi
            {
                Id = card.Id,
                Title = card.Title,
                CoverPath = card.CoverPath,
                CoverUrl = card.CoverUrl,
                PageUrl = card.PageUrl,
                UpdateText = card.UpdateText,
                SeasonLabel = card.SeasonLabel,
                AddedAtUtc = DateTime.UtcNow
            });
            added = true;
        }

        _config.FavoriteBangumis = list;
        _config = _configService.Save(_config);
        SyncAllVisibleFavoriteStates();
        RefreshFavoritesCollection();
        ShowToast(added ? $"已收藏「{card.Title}」" : $"已取消收藏「{card.Title}」");
    }

    private void ToggleFavoriteBtn_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button btn && btn.Tag is BangumiCard card)
        {
            ToggleFavorite(card);
        }
    }

    private void DetailFavoriteBtn_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_activeBangumiId)) return;
        var card = _activeBangumiCard ?? new BangumiCard
        {
            Id = _activeBangumiId,
            Title = _activeBangumiTitle,
            PageUrl = $"{_config.BaseUrl}/Home/Bangumi/{_activeBangumiId}"
        };
        ToggleFavorite(card);
    }

    private async void PosterCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is BangumiCard card && !string.IsNullOrWhiteSpace(card.Id))
        {
            _bangumiOriginTab = _activeNavTab;
            SwitchMainTab("search");
            MainPageScroller.ScrollToHome();
            await LoadBangumiDetailAsync(card.Id, card);
        }
    }

    private void FavoritesFilterBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshFavoritesCollection();
}

internal static class TorrentItemExtensions
{
    public static string subtitleTypeOrEmpty(this TorrentItem item) => item.SubtitleType ?? "";
}
