using NopeNote.Core.Vault;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 附件回收站判断错误的代价是删掉用户文件，所以这里把“谁算被引用”和
/// “搬走而不是删掉”两条边界都钉住。
/// </summary>
public class AttachmentGcTests
{
    private static readonly string OrphanName = new string('a', 64) + ".png";
    private static readonly string ReferencedName = new string('b', 64) + ".pdf";
    private static readonly string TrashedName = new string('c', 64) + ".jpg";

    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    private static VaultFixture WithAttachments(VaultFixture fixture)
    {
        fixture.Write($".vault/atts/{OrphanName}", "orphan");
        fixture.Write($".vault/atts/{ReferencedName}", "referenced");
        fixture.Write($".vault/atts/{TrashedName}", "trashed");
        fixture.Write(".vault/atts/readme.txt", "not an attachment name");
        return fixture;
    }

    private static string NoteWith(string body)
        => $"""
        ---
        id: {VaultFixture.NoteId:D}
        created: 2026-11-21T09:00:00Z
        updated: 2026-11-21T09:10:00Z
        title: Sample
        ---

        {body}
        """;

    [Fact]
    public async Task ScanReportsOnlyUnreferencedAttachments()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            WithAttachments(fixture);
            fixture.Write($".vault/notes/{VaultFixture.NoteId:D}.md", NoteWith($"![x](../atts/{ReferencedName})"));

            AttachmentGcPlan plan = AttachmentGc.Scan(store);

            Assert.Equal(2, plan.Count);
            Assert.Equal(1, plan.ReferencedCount);
            Assert.Equal(new[] { OrphanName, TrashedName }, plan.Orphans.Select(o => o.Name));
            Assert.Equal(6 + 7, plan.Bytes);
        }
    }

    [Fact]
    public async Task AnAttachmentOnlyTheTrashUsesIsKept()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            WithAttachments(fixture);
            fixture.Write($".trash/{VaultFixture.NoteId:D}.md", NoteWith($"![x](../atts/{TrashedName})"));

            AttachmentGcPlan plan = AttachmentGc.Scan(store);

            Assert.DoesNotContain(TrashedName, plan.Orphans.Select(o => o.Name));
            Assert.Equal(1, plan.ReferencedCount);
            Assert.Equal(2, plan.Count);
        }
    }

    [Fact]
    public async Task FilesThatAreNotShapedLikeAnAttachmentAreIgnored()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            fixture.Write(".vault/atts/readme.txt", "notes to self");
            fixture.Write(".vault/atts/notes.md", "not hashed");

            AttachmentGcPlan plan = AttachmentGc.Scan(store);

            Assert.Equal(0, plan.Count);
            Assert.Equal(0, plan.ReferencedCount);
        }
    }

    [Fact]
    public async Task QuarantineMovesTheOrphansAndWritesAManifest()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            WithAttachments(fixture);
            fixture.Write($".vault/notes/{VaultFixture.NoteId:D}.md", NoteWith($"../atts/{ReferencedName}"));
            AttachmentGcPlan plan = AttachmentGc.Scan(store);

            int moved = AttachmentGc.Quarantine(store, plan);

            Assert.Equal(2, moved);
            Assert.False(File.Exists(Path.Combine(fixture.Root, ".vault", "atts", OrphanName)));
            Assert.True(File.Exists(Path.Combine(fixture.Root, ".vault", "atts", ReferencedName)));
            Assert.True(AttachmentGc.HasQuarantine(store));

            string[] manifests = Directory.EnumerateFiles(
                Path.Combine(fixture.Root, ".tmp", ".cache", "att-gc"),
                "manifest.json",
                SearchOption.AllDirectories).ToArray();
            string manifest = Assert.Single(manifests);
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifest));
            Assert.Equal(2, document.RootElement.GetProperty("files").GetArrayLength());
        }
    }

    [Fact]
    public async Task QuarantineWithNothingToDoLeavesNoFolder()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            AttachmentGcPlan plan = AttachmentGc.Scan(store);

            Assert.Equal(0, plan.Count);
            Assert.Equal(0, AttachmentGc.Quarantine(store, plan));
            Assert.False(AttachmentGc.HasQuarantine(store));
        }
    }

    [Fact]
    public async Task PurgingCountsTheFilesItDeleted()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            WithAttachments(fixture);
            AttachmentGcPlan plan = AttachmentGc.Scan(store);
            AttachmentGc.Quarantine(store, plan);

            int deleted = AttachmentGc.PurgeQuarantine(store);

            // 三件没人引用的附件，加一份清单。
            Assert.Equal(4, deleted);
            Assert.False(AttachmentGc.HasQuarantine(store));
        }
    }

    [Fact]
    public async Task PurgingWithoutAQuarantineDeletesNothing()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Assert.Equal(0, AttachmentGc.PurgeQuarantine(store));
        }
    }

    [Fact]
    public async Task QuarantineRefusesAReadOnlyVault()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            WithAttachments(fixture);
            var readOnly = new ReadOnlyStore(store);
            AttachmentGcPlan plan = AttachmentGc.Scan(readOnly);

            Assert.Throws<VaultReadOnlyException>(() => AttachmentGc.Quarantine(readOnly, plan));
            Assert.Throws<VaultReadOnlyException>(() => AttachmentGc.PurgeQuarantine(readOnly));
        }
    }

    [Fact]
    public void ScanRejectsANullStore()
    {
        Assert.Throws<ArgumentNullException>(() => AttachmentGc.Scan(null!));
    }

    /// <summary>只把能力标志改成只读，其余调用仍然转发给真实仓库。</summary>
    private sealed class ReadOnlyStore : IVaultStore
    {
        private readonly IVaultStore _inner;

        public ReadOnlyStore(IVaultStore inner) => _inner = inner;

        public string RootPath => _inner.RootPath;

        public VaultMetadata Metadata => _inner.Metadata;

        public VaultCapabilities Capabilities => _inner.Capabilities with { Writable = false };

        public Task<NoteScanResult> ScanNotesAsync(System.Threading.CancellationToken cancellationToken = default)
            => _inner.ScanNotesAsync(cancellationToken);

        public Task<Notes.NoteDocument?> ReadNoteAsync(Guid id, System.Threading.CancellationToken cancellationToken = default)
            => _inner.ReadNoteAsync(id, cancellationToken);

        public Task<Notes.NoteDocument> CreateNoteAsync(
            string title,
            string body,
            System.Collections.Generic.IReadOnlyList<string>? tags = null,
            bool pinned = false,
            DateTimeOffset? createdAt = null,
            DateTimeOffset? updatedAt = null,
            string? folder = null,
            System.Threading.CancellationToken cancellationToken = default)
            => _inner.CreateNoteAsync(title, body, tags, pinned, createdAt, updatedAt, folder, cancellationToken);

        public Task<Notes.NoteDocument> UpdateNoteAsync(
            Guid id,
            string? body = null,
            string? title = null,
            System.Collections.Generic.IReadOnlyList<string>? tags = null,
            bool? pinned = null,
            DateTimeOffset? expectedUpdated = null,
            string? folder = null,
            System.Threading.CancellationToken cancellationToken = default,
            string? expectedHash = null)
            => _inner.UpdateNoteAsync(id, body, title, tags, pinned, expectedUpdated, folder, cancellationToken, expectedHash);

        public Task TrashNoteAsync(Guid id, System.Threading.CancellationToken cancellationToken = default)
            => _inner.TrashNoteAsync(id, cancellationToken);

        public Task RestoreNoteAsync(Guid id, System.Threading.CancellationToken cancellationToken = default)
            => _inner.RestoreNoteAsync(id, cancellationToken);

        public Task PurgeNoteAsync(Guid id, System.Threading.CancellationToken cancellationToken = default)
            => _inner.PurgeNoteAsync(id, cancellationToken);

        public Task<System.Collections.Generic.IReadOnlyList<TrashNoteSummary>> ListTrashAsync(
            System.Threading.CancellationToken cancellationToken = default)
            => _inner.ListTrashAsync(cancellationToken);

        public Task<Notes.NoteDocument?> ReadTrashAsync(Guid id, System.Threading.CancellationToken cancellationToken = default)
            => _inner.ReadTrashAsync(id, cancellationToken);

        public Task<System.Collections.Generic.IReadOnlyList<VaultSnapshotInfo>> ListHistoryAsync(
            Guid id,
            System.Threading.CancellationToken cancellationToken = default)
            => _inner.ListHistoryAsync(id, cancellationToken);

        public Task<Notes.NoteDocument?> ReadHistoryAsync(
            Guid id,
            string snapshotName,
            System.Threading.CancellationToken cancellationToken = default)
            => _inner.ReadHistoryAsync(id, snapshotName, cancellationToken);

        public Task<AttachmentWriteResult> SaveAttachmentAsync(
            Stream content,
            string extension,
            System.Threading.CancellationToken cancellationToken = default)
            => _inner.SaveAttachmentAsync(content, extension, cancellationToken);

        public Task RegisterAttachmentAsync(string sha256, System.Threading.CancellationToken cancellationToken = default)
            => _inner.RegisterAttachmentAsync(sha256, cancellationToken);

        public Task RegisterAttachmentRemovalAsync(string name, System.Threading.CancellationToken cancellationToken = default)
            => _inner.RegisterAttachmentRemovalAsync(name, cancellationToken);

        public Task FlushAsync(System.Threading.CancellationToken cancellationToken = default)
            => _inner.FlushAsync(cancellationToken);
    }
}
