using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MikanMagnetApp.Models;

public sealed class DownloadTaskItem : INotifyPropertyChanged
{
    private bool _isChecked = true;
    private string _status = "待下载";
    private string _statusDetail = "";
    private double _progress;
    private bool _isActive;
    private string _localSavedPath = "";

    public string Id { get; set; } = "";
    public string InfoHash { get; set; } = "";
    public string Title { get; set; } = "";
    public string EpisodeDisplay { get; set; } = "";
    public string Size { get; set; } = "";
    public string Magnet { get; set; } = "";
    public string AnimeFolderName { get; set; } = "";

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked != value)
            {
                _isChecked = value;
                OnPropertyChanged();
            }
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            if (_status != value)
            {
                _status = value;
                OnPropertyChanged();
            }
        }
    }

    public string StatusDetail
    {
        get => _statusDetail;
        set
        {
            if (_statusDetail != value)
            {
                _statusDetail = value;
                OnPropertyChanged();
            }
        }
    }

    public double Progress
    {
        get => _progress;
        set
        {
            if (_progress != value)
            {
                _progress = value;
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

    public string LocalSavedPath
    {
        get => _localSavedPath;
        set
        {
            if (_localSavedPath != value)
            {
                _localSavedPath = value;
                OnPropertyChanged();
            }
        }
    }

    public bool HasEpisode => !string.IsNullOrWhiteSpace(EpisodeDisplay);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
