using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;

namespace NopeNote.Windows.Services;

/// <summary>
/// Host adapter for <see cref="VaultSession"/>: supplies the configured folder,
/// the machine id, the legacy import source and the logging sinks, then forwards
/// the session's state to the UI. Open/create/git/import/diagnose order lives in
/// Core so a CLI or MCP host can run it without this project.
/// </summary>
public sealed class VaultService
{
    private readonly SettingsHelper _settings;

    private VaultSession? _session;

    public VaultService(SettingsHelper settings)
    {
        _settings = settings;
    }

    public VaultOpenResult? OpenResult => _session?.OpenResult;

    public IVaultStore? Store => _session?.Store;

    public bool IsWritable => _session?.IsWritable == true;

    /// <summary>每次笔记数据发生增删改后递增，缓存页面据此判断是否需要重新加载。</summary>
    public int DataVersion { get; private set; }

    /// <summary>True once the notes page has shown the structural report for this open.</summary>
    public bool DiagnosticsReported { get; set; }

    /// <summary>Raised on the background pump when a queue git commit fails.</summary>
    public event Action<string>? CommitFailed;

    public void NotifyDataChanged()
    {
        DataVersion++;
    }

    public bool HasPendingCommits => _session?.HasPendingCommits == true;

    public string VaultPath => _settings.VaultPath;

    /// <summary>Waits for queued git commits, bounded by <paramref name="timeout"/>.</summary>
    public Task<bool> FlushCommitsAsync(TimeSpan timeout)
        => Session().FlushAsync(timeout);

    /// <summary>Runs the structural validator once per open and caches the report.</summary>
    public Task<VaultValidationReport?> DiagnoseAsync(CancellationToken cancellationToken = default)
        => Session().DiagnoseAsync(cancellationToken);

    public Task<VaultOpenResult> GetVaultAsync()
        => Session().OpenAsync();

    public void Reset()
    {
        _session = null;
        DiagnosticsReported = false;
    }

    /// <summary>Creates the session on first use; Reset drops it so the next call reopens.</summary>
    private VaultSession Session()
        => _session ??= CreateSession();

    private VaultSession CreateSession()
    {
        return new VaultSession(new VaultSessionOptions
        {
            VaultPath = _settings.VaultPath,
            DeviceId = _settings.DeviceId,
            LegacyNotesDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NopeNote",
                "Notes"),
            IsLegacyImportDone = () => _settings.LegacyImportDone,
            MarkLegacyImportDone = () =>
            {
                _settings.LegacyImportDone = true;
                _settings.Save();
            },
            Verbose = FileLog.Verbose,
            Warn = FileLog.Warn,
            CommitFailed = OnCommitFailed,
        });
    }

    private void OnCommitFailed(Exception exception)
    {
        FileLog.Error($"git commit failed: {exception.Message}", exception);
        CommitFailed?.Invoke(exception.Message);
    }
}
