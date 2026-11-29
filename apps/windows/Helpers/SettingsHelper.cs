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
    private string _vaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NopeNote",
        "Vault");
    private string? _vaultPathOverride;

    public ElementTheme SelectedAppTheme { get; set; } = ElementTheme.Default;

    /// <summary>
    /// 当前仓库路径。带 <c>--vault</c> 启动时先返回本次的运行值而不写回设置；
    /// 运行中显式改仓库（设置页切换）即视为新的持久值。
    /// </summary>
    public string VaultPath
    {
        get => _vaultPathOverride ?? _vaultPath;
        set
        {
            _vaultPath = value;
            _vaultPathOverride = null;
        }
    }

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

    /// <summary>默认构造：读写 %LOCALAPPDATA%\NopeNote\settings.json。</summary>
    public SettingsHelper()
        : this(null, null)
    {
    }

    /// <param name="settingsPath">替代的设置文件路径；为空时用默认位置。</param>
    /// <param name="vaultPathOverride">本次运行使用的仓库路径，不写回设置文件。</param>
    public SettingsHelper(string? settingsPath, string? vaultPathOverride)
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NopeNote");
        string path = string.IsNullOrWhiteSpace(settingsPath)
            ? Path.Combine(folder, "settings.json")
            : settingsPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _file = new SettingsFile(path);
        Load();
        if (!string.IsNullOrWhiteSpace(vaultPathOverride))
        {
            _vaultPathOverride = vaultPathOverride;
        }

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
