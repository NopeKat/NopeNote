using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using System.Text;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class GitVaultStoreTests
{
    [Fact]
    public async Task CreateNote_CommitsWithCreateMessage()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter();
        GitVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);

        NoteDocument note = await store.CreateNoteAsync("t", "b");
        await store.FlushAsync();

        Assert.Equal($"note: create {note.Summary.Id:D}", Assert.Single(committer.Messages));
    }

    [Fact]
    public async Task UpdateWithoutDebounce_CommitsEachSave()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter();
        GitVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);

        await store.UpdateNoteAsync(VaultFixture.NoteId, "第一版");
        await store.UpdateNoteAsync(VaultFixture.NoteId, "第二版");
        await store.FlushAsync();

        Assert.Equal(2, committer.Messages.Count);
        Assert.All(committer.Messages, message => Assert.Equal($"note: update {VaultFixture.NoteId:D}", message));
    }

    [Fact]
    public async Task ContinuousEdits_ShareOneCommitInsideDebounceWindow()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter();
        var store = (GitVaultStore)Decorated(
            await OpenAsync(fixture),
            committer,
            TimeSpan.FromMilliseconds(150));

        await store.UpdateNoteAsync(VaultFixture.NoteId, "一");
        await store.UpdateNoteAsync(VaultFixture.NoteId, "二");
        await store.UpdateNoteAsync(VaultFixture.NoteId, "三");
        await store.FlushAsync();

        Assert.Equal($"note: update {VaultFixture.NoteId:D}", Assert.Single(committer.Messages));
    }

    [Fact]
    public async Task TrashRestoreAndPurge_CommitTheirOwnMessages()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter();
        GitVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);

        await store.TrashNoteAsync(VaultFixture.NoteId);
        await store.RestoreNoteAsync(VaultFixture.NoteId);
        await store.PurgeNoteAsync(VaultFixture.NoteId);
        await store.FlushAsync();

        Assert.Equal(
            new[]
            {
                $"note: trash {VaultFixture.NoteId:D}",
                $"note: restore {VaultFixture.NoteId:D}",
                $"note: purge {VaultFixture.NoteId:D}",
            },
            committer.Messages);
    }

    [Fact]
    public async Task FailedCommit_DoesNotBreakTheSave()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter { Fail = true };
        IVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);

        NoteDocument note = await store.CreateNoteAsync("t", "正文保持不变");

        Assert.Contains("正文保持不变", note.Body);
        Assert.NotNull(await store.ReadNoteAsync(note.Summary.Id));
    }

    [Fact]
    public async Task NewVault_WritesGitEnabledSetting()
    {
        string root = Path.Combine(Path.GetTempPath(), "nopenote-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            await VaultStoreFactory.CreateAsync(root);

            string settingsPath = Path.Combine(root, ".settings", "settings.json");
            Assert.True(File.Exists(settingsPath));
            Assert.Contains("git.enabled", File.ReadAllText(settingsPath));
            Assert.True(VaultSettings.Read(root).GitEnabled);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void GitEnabledSetting_CanBeSwitchedOff()
    {
        string root = Path.Combine(Path.GetTempPath(), "nopenote-settings-off-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            VaultSettings.Write(root, new VaultSettings(GitEnabled: false));

            Assert.False(VaultSettings.Read(root).GitEnabled);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task FailedWrite_LeavesNoCommit()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter();
        GitVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);

        await Assert.ThrowsAsync<VaultNoteNotFoundException>(
            () => store.UpdateNoteAsync(Guid.NewGuid(), "nowhere"));
        await store.FlushAsync();

        Assert.Empty(committer.Messages);
    }

    [Fact]
    public async Task RejectedConflict_LeavesNoCommit()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter();
        GitVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);
        NoteDocument before = (await store.ReadNoteAsync(VaultFixture.NoteId))!;

        await Assert.ThrowsAsync<VaultConflictException>(
            () => store.UpdateNoteAsync(
                VaultFixture.NoteId,
                "rejected",
                expectedUpdated: before.Summary.Updated.AddMinutes(-5)));
        await store.FlushAsync();

        Assert.Empty(committer.Messages);
    }

    [Fact]
    public async Task HasPendingCommits_TracksTheQueue()
    {
        using var fixture = new VaultFixture();
        var committer = new BlockingCommitter();
        GitVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);

        Assert.False(store.HasPendingCommits);

        await store.CreateNoteAsync("pending", "body");
        Assert.True(store.HasPendingCommits);

        committer.Release();
        await store.FlushAsync();
        Assert.False(store.HasPendingCommits);
    }

    [Fact]
    public async Task NewAttachment_CommitsUnderItsHash()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter();
        GitVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);

        AttachmentWriteResult result = await store.SaveAttachmentAsync(
            new MemoryStream(Encoding.UTF8.GetBytes("picture")),
            "png");
        await store.FlushAsync();

        Assert.True(result.Created);
        Assert.Equal($"atts: add {result.Sha256}", Assert.Single(committer.Messages));
    }

    [Fact]
    public async Task DuplicateAttachment_CommitsNothing()
    {
        using var fixture = new VaultFixture();
        IVaultStore inner = await OpenAsync(fixture);

        var first = new RecordingCommitter();
        await Decorated(inner, first, TimeSpan.Zero).SaveAttachmentAsync(
            new MemoryStream(Encoding.UTF8.GetBytes("picture")),
            "png");

        var second = new RecordingCommitter();
        GitVaultStore store = Decorated(inner, second, TimeSpan.Zero);
        AttachmentWriteResult duplicate = await store.SaveAttachmentAsync(
            new MemoryStream(Encoding.UTF8.GetBytes("picture")),
            "png");
        await store.FlushAsync();

        Assert.False(duplicate.Created);
        Assert.Empty(second.Messages);
    }

    [Fact]
    public async Task RegisterAttachment_CommitsWithoutDiskWork()
    {
        using var fixture = new VaultFixture();
        var committer = new RecordingCommitter();
        GitVaultStore store = Decorated(await OpenAsync(fixture), committer, TimeSpan.Zero);
        string hash = new('b', 64);

        await store.RegisterAttachmentAsync(hash);
        await store.RegisterAttachmentRemovalAsync($"{hash}.png");
        await store.FlushAsync();

        Assert.Equal(
            new[] { $"atts: add {hash}", $"atts: remove {hash}.png" },
            committer.Messages);
    }

    [Fact]
    public async Task ReadsPassStraightThrough()
    {
        using var fixture = new VaultFixture();
        IVaultStore inner = await OpenAsync(fixture);
        GitVaultStore store = Decorated(inner, new RecordingCommitter(), TimeSpan.FromMilliseconds(20));

        await store.UpdateNoteAsync(VaultFixture.NoteId, "v2");
        await store.FlushAsync();

        Assert.Equal("Sample note", (await store.ReadNoteAsync(VaultFixture.NoteId))!.Summary.Title);
        Assert.Single(await store.ListHistoryAsync(VaultFixture.NoteId));
        Assert.Single((await store.ScanNotesAsync()).Notes);
        Assert.Equal(fixture.Root, store.RootPath);
        Assert.Same(inner.Metadata, store.Metadata);
        Assert.Equal(inner.Capabilities, store.Capabilities);
    }

    private static GitVaultStore Decorated(IVaultStore inner, IVaultGitCommitter committer, TimeSpan debounce)
        => new(inner, committer, debounce);

    private static async Task<IVaultStore> OpenAsync(VaultFixture fixture)
    {
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        Assert.NotNull(opened.Store);
        return opened.Store!;
    }

    private sealed class BlockingCommitter : IVaultGitCommitter
    {
        private readonly TaskCompletionSource<bool> _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _release.TrySetResult(true);

        public async Task<bool> CommitAsync(string message, CancellationToken cancellationToken = default)
        {
            await _release.Task.ConfigureAwait(false);
            return true;
        }
    }

    private sealed class RecordingCommitter : IVaultGitCommitter
    {
        public List<string> Messages { get; } = new();

        public bool Fail { get; init; }

        public Task<bool> CommitAsync(string message, CancellationToken cancellationToken = default)
        {
            if (Fail)
            {
                throw new IOException("commit failed");
            }

            Messages.Add(message);
            return Task.FromResult(true);
        }
    }
}
