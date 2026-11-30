using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;

namespace MikanMagnetApp.Models;

public sealed class BangumiCard : INotifyPropertyChanged
{
    private BitmapImage? _coverImage;
    private bool _isCoverLoading = true;
    private bool _isActive;
    private bool _isFavorite;
    private string _watchStatus = "watching";

    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string CoverPath { get; set; } = "";
    public string CoverUrl { get; set; } = "";
    public string PageUrl { get; set; } = "";
    public string UpdateText { get; set; } = "";
    public string SeasonLabel { get; set; } = "";

    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (_isFavorite != value)
            {
                _isFavorite = value;
                OnPropertyChanged();
            }
        }
    }

    public string WatchStatus
    {
        get => _watchStatus;
        set
        {
            var normalized = NormalizeWatchStatus(value);
            if (!string.Equals(_watchStatus, normalized, System.StringComparison.Ordinal))
            {
                _watchStatus = normalized;
                OnPropertyChanged();
                OnPropertyChanged(nameof(WatchStatusLabel));
            }
        }
    }

    public string WatchStatusLabel => _watchStatus switch
    {
        "wish" => "想看",
        "watched" => "看过",
        "onhold" => "搁置",
        "dropped" => "抛弃",
        _ => "在看"
    };

    public static string NormalizeWatchStatus(string? status) => status?.Trim().ToLowerInvariant() switch
    {
        "wish" => "wish",
        "watched" => "watched",
        "onhold" => "onhold",
        "dropped" => "dropped",
        _ => "watching"
    };

    public BitmapImage? CoverImage
    {
        get => _coverImage;
        set
        {
            if (!Equals(_coverImage, value))
            {
                _coverImage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasCoverImage));
            }
        }
    }

    public bool IsCoverLoading
    {
        get => _isCoverLoading;
        set
        {
            if (_isCoverLoading != value)
            {
                _isCoverLoading = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive != value)
            {
                _isActive = value;
                OnPropertyChanged();
            }
        }
    }

    public bool HasCoverImage => _coverImage != null;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
