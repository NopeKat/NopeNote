namespace NopeNote.Core.Vault;

/// <summary>
/// Host-supplied inputs for one vault session. The session never reads app
/// settings itself: the path, the machine identity, the legacy import source
/// and every side effect (persisting the import flag, logging, commit failure)
/// arrive through these properties, so a CLI or an MCP host can run the same
/// session without the Windows project.
/// </summary>
public sealed class VaultSessionOptions
{
    /// <summary>The folder the user picked; the session decides whether it holds a vault.</summary>
    public required string VaultPath { get; init; }

    /// <summary>Stable machine id used in conflict copy names; null falls back to the store default.</summary>
    public string? DeviceId { get; init; }

    /// <summary>Where the development build kept plain text notes; null skips the import.</summary>
    public string? LegacyNotesDirectory { get; init; }

    /// <summary>Reads the host's one-time import flag; the session does not own that state.</summary>
    public Func<bool>? IsLegacyImportDone { get; init; }

    /// <summary>Called after the import pass finishes so the host can persist the flag.</summary>
    public Action? MarkLegacyImportDone { get; init; }

    /// <summary>Builds the git committer for a repository path; null uses the git executable.</summary>
    public Func<string, IVaultGitCommitter>? CreateCommitter { get; init; }

    /// <summary>Routine progress, such as a successful open.</summary>
    public Action<string>? Verbose { get; init; }

    /// <summary>Recoverable problems, such as a failed open or a failed flush.</summary>
    public Action<string>? Warn { get; init; }

    /// <summary>Raised on the commit pump when a queued git commit fails.</summary>
    public Action<Exception>? CommitFailed { get; init; }
}

/// <summary>
/// One open cycle of a vault, independent of any UI: create it when the chosen
/// folder is empty, wire local git when the repository enables it, import the
/// development notes once, and cache the structural validation report.
/// Single-operation reads and writes stay on <see cref="IVaultStore"/>; the
/// session owns the order and the state between those operations.
/// </summary>
public sealed class VaultSession
{
    private readonly VaultSessionOptions _options;

    private Task<VaultOpenResult>? _opening;
    private VaultValidationReport? _diagnostics;
    private bool _diagnosticsChecked;
    private bool _gitChecked;

    public VaultSession(VaultSessionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public VaultOpenResult? OpenResult { get; private set; }

    public IVaultStore? Store => OpenResult?.Store;

    public bool IsWritable => Store?.Capabilities.Writable == true;

    /// <summary>True while any queued or running git commit is outstanding.</summary>
    public bool HasPendingCommits => Store is GitVaultStore git && git.HasPendingCommits;

    /// <summary>Opens the vault once; every later caller awaits the same result.</summary>
    public Task<VaultOpenResult> OpenAsync()
        => _opening ??= OpenCoreAsync();

    /// <summary>Waits for queued git commits, bounded by <paramref name="timeout"/>.</summary>
    public async Task<bool> FlushAsync(TimeSpan timeout)
    {
        IVaultStore? store = Store;
        if (store is null)
        {
            return true;
        }

        try
        {
            await store.FlushAsync().WaitAsync(timeout).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is TimeoutException or IOException)
        {
            _options.Warn?.Invoke($"vault flush failed: {exception.Message}");
            return false;
        }
    }

    /// <summary>Runs the structural validator once per session and caches the report.</summary>
    public async Task<VaultValidationReport?> DiagnoseAsync(CancellationToken cancellationToken = default)
    {
        if (_diagnosticsChecked)
        {
            return _diagnostics;
        }

        _diagnosticsChecked = true;
        IVaultStore? store = Store;
        if (store is null)
        {
            return null;
        }

        try
        {
            _diagnostics = await VaultValidator.ValidateAsync(store, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _options.Warn?.Invoke($"vault validation failed: {exception.Message}");
            _diagnostics = null;
        }

        return _diagnostics;
    }

    private async Task<VaultOpenResult> OpenCoreAsync()
    {
        string path = _options.VaultPath;

        VaultOpenResult result = await VaultStoreFactory.OpenAsync(
            path,
            _options.DeviceId).ConfigureAwait(false);

        bool emptyOrMissing = await Task.Run(
            () => !Directory.Exists(path) || !Directory.EnumerateFileSystemEntries(path).Any())
            .ConfigureAwait(false);
        if (result.Status == VaultOpenStatus.NotAVault && emptyOrMissing)
        {
            result = await VaultStoreFactory.CreateAsync(path, _options.DeviceId).ConfigureAwait(false);
        }

        if (result.Status == VaultOpenStatus.Opened && result.Store is not null)
        {
            VaultSettings settings = await ReadVaultSettingsAsync(path).ConfigureAwait(false);

            if (settings.GitEnabled)
            {
                await EnsureGitAsync(path).ConfigureAwait(false);
                if (Directory.Exists(Path.Combine(path, ".git")))
                {
                    result = await WrapWithGitAsync(result, path).ConfigureAwait(false);
                }
            }

            await EnsureLegacyImportAsync(result.Store!, path, settings.GitEnabled).ConfigureAwait(false);
        }

        if (result.Status == VaultOpenStatus.Opened && result.Problem == VaultProblem.None)
        {
            _options.Verbose?.Invoke($"vault opened at {path}");
        }
        else
        {
            _options.Warn?.Invoke($"vault open: {result.Status}/{result.Problem} at {path}");
        }

        OpenResult = result;
        return result;
    }

    private async Task<VaultOpenResult> WrapWithGitAsync(VaultOpenResult result, string path)
    {
        IVaultStore? store = result.Store;
        if (store is null)
        {
            return result;
        }

        bool verified = await VaultGit.VerifyAsync(path).ConfigureAwait(false);
        if (!verified)
        {
            var readOnlyStore = new LocalVaultStore(
                path,
                store.Metadata,
                new VaultCapabilities(false, false, false, false),
                _options.DeviceId);
            return new VaultOpenResult(
                VaultOpenStatus.ReadOnly,
                readOnlyStore,
                VaultProblem.GitInvalid);
        }

        IVaultGitCommitter committer = _options.CreateCommitter?.Invoke(path)
            ?? new ProcessGitCommitter(path);
        return result with
        {
            Store = new GitVaultStore(store, committer, onCommitFailed: _options.CommitFailed),
        };
    }

    private static Task<VaultSettings> ReadVaultSettingsAsync(string path)
        => Task.Run(
            () =>
            {
                string settingsFile = Path.Combine(path, ".settings", "settings.json");
                if (!File.Exists(settingsFile))
                {
                    VaultSettings.Write(path, VaultSettings.Read(path));
                }

                return VaultSettings.Read(path);
            });

    private async Task EnsureGitAsync(string path)
    {
        if (_gitChecked || Directory.Exists(Path.Combine(path, ".git")))
        {
            return;
        }

        _gitChecked = true;
        await VaultGit.InitializeAsync(path).ConfigureAwait(false);
    }

    private async Task EnsureLegacyImportAsync(IVaultStore store, string vaultPath, bool gitEnabled)
    {
        if (_options.IsLegacyImportDone?.Invoke() == true)
        {
            return;
        }

        NoteScanResult scan = await store.ScanNotesAsync().ConfigureAwait(false);
        if (scan.Notes.Count > 0)
        {
            return;
        }

        string? legacyDirectory = _options.LegacyNotesDirectory;
        int imported = 0;
        if (legacyDirectory is not null)
        {
            try
            {
                imported = await Task.Run(
                    () => LegacyNotesImporter.ImportAsync(store, legacyDirectory))
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return;
            }
        }

        if (imported > 0 && gitEnabled)
        {
            await VaultGit.CommitAsync(vaultPath, $"meta: import {imported} notes").ConfigureAwait(false);
        }

        _options.MarkLegacyImportDone?.Invoke();
    }
}
