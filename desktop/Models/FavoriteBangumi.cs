using System;

namespace MikanMagnetApp.Models;

/// <summary>
/// Persisted user-favorited bangumi entry stored in config.json.
/// </summary>
public sealed class FavoriteBangumi
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string CoverPath { get; set; } = "";
    public string CoverUrl { get; set; } = "";
    public string PageUrl { get; set; } = "";
    public string UpdateText { get; set; } = "";
    public string SeasonLabel { get; set; } = "";
    public string WatchStatus { get; set; } = "watching";
    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;

    public FavoriteBangumi Clone() => new()
    {
        Id = Id,
        Title = Title,
        CoverPath = CoverPath,
        CoverUrl = CoverUrl,
        PageUrl = PageUrl,
        UpdateText = UpdateText,
        SeasonLabel = SeasonLabel,
        WatchStatus = WatchStatus,
        AddedAtUtc = AddedAtUtc
    };
}
