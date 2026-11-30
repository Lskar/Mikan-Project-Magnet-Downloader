using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MikanMagnetApp.Models;

public sealed class TorrentItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public string Id { get; set; } = "";
    public string InfoHash { get; set; } = "";
    public string Title { get; set; } = "";
    public string Magnet { get; set; } = "";
    public string TorrentUrl { get; set; } = "";
    public string EpisodeUrl { get; set; } = "";
    public string Size { get; set; } = "";
    public long SizeBytes { get; set; }
    public string PubDate { get; set; } = "";
    public long PubTimestamp { get; set; }
    public string Subgroup { get; set; } = "未知字幕组";
    public string SubgroupId { get; set; } = "";
    public string Resolution { get; set; } = "未知";
    public string Format { get; set; } = "未知";
    public bool FormatInferred { get; set; }
    public string SubtitleLang { get; set; } = "未知";
    public string SubtitleType { get; set; } = "未知";
    public string Codec { get; set; } = "未知";
    public string BitDepth { get; set; } = "未知";
    public string Source { get; set; } = "未知";
    public bool IsBatch { get; set; }
    public string Episode { get; set; } = "";
    public double EpisodeNum { get; set; } = 10000;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public bool HasEpisode => !string.IsNullOrWhiteSpace(Episode);
    public string EpisodeDisplay => string.IsNullOrWhiteSpace(Episode)
        ? ""
        : (IsBatch ? Episode : $"EP {Episode}");

    public string FormatDisplay => FormatInferred ? $"{Format} (推)" : Format;
    public bool HasResolution => Resolution != "未知";
    public bool HasFormat => Format != "未知";
    public bool HasSubtitleLang => SubtitleLang != "未知";
    public bool HasSubtitleType => SubtitleType != "未知";
    public bool HasCodec => Codec != "未知";
    public bool HasSource => Source != "未知";
    public bool HasTorrent => !string.IsNullOrWhiteSpace(TorrentUrl);
    public bool HasEpisodeUrl => !string.IsNullOrWhiteSpace(EpisodeUrl);

    public string MetaLine
    {
        get
        {
            var hasSize = !string.IsNullOrWhiteSpace(Size);
            var hasDate = !string.IsNullOrWhiteSpace(PubDate);
            if (hasSize && hasDate) return $"{Size}  |  {PubDate}";
            if (hasSize) return Size;
            if (hasDate) return PubDate;
            return "-";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
