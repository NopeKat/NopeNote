using Microsoft.UI.Xaml;
using System;
using System.IO;
using NopeNote.Core.Notes;
using NopeNote.Windows.Services;
using System.Text.Json.Serialization;

namespace NopeNote.Windows.Helpers;

public sealed class SettingsHelper
{
    private readonly SettingsFile _file;

    public ElementTheme SelectedAppTheme { get; set; } = ElementTheme.Default;

    public string VaultPath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NopeNote",
        "Vault");

    public bool LegacyImportDone { get; set; }

    public string SelectedAppLanguage { get; set; } = string.Empty;

    public string AppLockSalt { get; set; } = string.Empty;

    public string AppLockHash { get; set; } = string.Empty;

    /// <summary>Stable 8-character lowercase id used in conflict copy names.</summary>
    public string DeviceId { get; private set; } = string.Empty;

    /// <summary>When on, the log also records routine events such as each vault open.</summary>
    public bool VerboseLogging { get; set; }

    /// <summary>Last normal (non-maximized) window size in DIPs; 0 means none saved yet.</summary>
    public double WindowWidth { get; set; }

    public double WindowHeight { get; set; }

    public bool HasAppLock => !string.IsNullOrWhiteSpace(AppLockSalt) &&
                              !string.IsNullOrWhiteSpace(AppLockHash);

    public SettingsHelper()
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NopeNote");
        Directory.CreateDirectory(folder);
        _file = new SettingsFile(Path.Combine(folder, "settings.json"));
        Load();
        EnsureDeviceId();
    }

    private readonly object _saveLock = new();
    private static readonly TimeSpan DeferredSaveDelay = TimeSpan.FromMilliseconds(250);
    private System.Threading.Timer? _deferredSaveTimer;
    private bool _deferredPending;

    /// <summary>Writes settings now. The file is replaced atomically so a crash
    /// mid-write cannot leave a truncated settings.json behind.</summary>
    public void Save()
    {
        lock (_saveLock)
        {
            _deferredPending = false;
            WriteNow();
        }
    }

    /// <summary>Coalesces rapid changes (theme switching) into one write.</summary>
    public void SaveDeferred()
    {
        lock (_saveLock)
        {
            _deferredPending = true;
            _deferredSaveTimer ??= new System.Threading.Timer(
                _ => FlushDeferred(),
                null,
                System.Threading.Timeout.Infinite,
                System.Threading.Timeout.Infinite);
            _deferredSaveTimer.Change(
                (int)DeferredSaveDelay.TotalMilliseconds,
                System.Threading.Timeout.Infinite);
        }
    }

    /// <summary>Pushes a deferred write immediately, e.g. before the window closes.</summary>
    public void FlushDeferred()
    {
        lock (_saveLock)
        {
            if (!_deferredPending)
            {
                return;
            }

            _deferredPending = false;
            WriteNow();
        }
    }

    private void WriteNow()
    {
        _file.Write(new SettingsDto
        {
            SelectedAppTheme = SelectedAppTheme,
            VaultPath = VaultPath,
            LegacyImportDone = LegacyImportDone,
            SelectedAppLanguage = SelectedAppLanguage,
            AppLockSalt = AppLockSalt,
            AppLockHash = AppLockHash,
            DeviceId = DeviceId,
            VerboseLogging = VerboseLogging,
            WindowWidth = WindowWidth,
            WindowHeight = WindowHeight,
        });
    }
    private void EnsureDeviceId()
    {
        if (IsValidDeviceId(DeviceId))
        {
            return;
        }

        DeviceId = GenerateDeviceId();
        try
        {
            Save();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Keep the generated id for this session when the file is locked.
        }
    }

    private static bool IsValidDeviceId(string? value) => DeviceIdentity.IsValid(value);

    private static string GenerateDeviceId() => DeviceIdentity.Generate();

    private void Load()
    {
        if (!_file.Exists)
        {
            return;
        }

        SettingsDto? dto = _file.Read();
        if (dto is null)
        {
            // 坏文件按默认主题起步，其余保持构造里的默认值。
            SelectedAppTheme = ElementTheme.Default;
            return;
        }

        SelectedAppTheme = dto.SelectedAppTheme;
        LegacyImportDone = dto.LegacyImportDone;
        SelectedAppLanguage = dto.SelectedAppLanguage ?? string.Empty;
        AppLockSalt = dto.AppLockSalt ?? string.Empty;
        AppLockHash = dto.AppLockHash ?? string.Empty;
        DeviceId = dto.DeviceId ?? string.Empty;
        VerboseLogging = dto.VerboseLogging;
        WindowWidth = dto.WindowWidth;
        WindowHeight = dto.WindowHeight;
        if (!string.IsNullOrWhiteSpace(dto.VaultPath))
        {
            VaultPath = dto.VaultPath;
        }
    }
}

internal sealed class SettingsDto
{
    public ElementTheme SelectedAppTheme { get; set; }

    public string? VaultPath { get; set; }

    public bool LegacyImportDone { get; set; }

    public string? SelectedAppLanguage { get; set; }

    public string? AppLockSalt { get; set; }

    public string? AppLockHash { get; set; }

    public string? DeviceId { get; set; }

    public bool VerboseLogging { get; set; }

    public double WindowWidth { get; set; }

    public double WindowHeight { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SettingsDto))]
internal partial class SettingsJsonContext : JsonSerializerContext
{
}
