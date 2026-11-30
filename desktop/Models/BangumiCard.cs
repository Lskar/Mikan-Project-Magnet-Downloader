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
