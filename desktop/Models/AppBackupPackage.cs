using System;

namespace MikanMagnetApp.Models;

public sealed class AppBackupPackage
{
    public const string FormatId = "MikanMagnetStudio.Backup";
    public const int CurrentSchemaVersion = 1;

    public string Format { get; set; } = FormatId;
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string AppVersion { get; set; } = "2.1.0";
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public AppConfig Data { get; set; } = new();
}
