using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 存储层是所有写入的最后一环。这里出错不是显示问题，而是笔记内容被截断、
/// 被写坏，或者磁盘上留下一堆没人认领的临时文件。
/// </summary>
public class StorageTests
{
    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    private static string NotesDirectory(VaultFixture fixture)
        => Path.Combine(fixture.Root, ".vault", "notes");

    private static string NotePath(VaultFixture fixture, Guid id)
        => Path.Combine(NotesDirectory(fixture), id.ToString("D") + ".md");

    [Fact]
    public async Task EveryWriteLeavesNoTempFileBehind()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            NoteDocument created = await store.CreateNoteAsync("Temp check", "one");
            await store.UpdateNoteAsync(created.Summary.Id, body: "two");
            await store.UpdateNoteAsync(VaultFixture.NoteId, title: "renamed");

            Assert.Empty(Directory.EnumerateFiles(NotesDirectory(fixture), "*.tmp-*"));
            Assert.Empty(Directory.EnumerateFiles(Path.Combine(fixture.Root, ".tmp"), "*", SearchOption.AllDirectories));
        }
    }

    [Fact]
    public async Task NotesAreWrittenAsUtf8WithoutBomAndWithLfEndings()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            NoteDocument created = await store.CreateNoteAsync("编码检查", "第一行\n第二行");

            byte[] bytes = File.ReadAllBytes(NotePath(fixture, created.Summary.Id));

            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
            Assert.DoesNotContain((byte)'\r', bytes);
            Assert.Contains("第一行", Encoding.UTF8.GetString(bytes));
        }
    }

    [Fact]
    public async Task TheContentHashMatchesTheBytesOnDisk()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            NoteDocument created = await store.CreateNoteAsync("Hash check", "body line");

            byte[] bytes = File.ReadAllBytes(NotePath(fixture, created.Summary.Id));
            string expected = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

            Assert.Equal(expected, created.ContentHash);
        }
    }

    [Fact]
    public async Task TrashingMovesTheFileAndKeepsItsText()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            string before = File.ReadAllText(NotePath(fixture, id));

            await store.TrashNoteAsync(id);

            Assert.False(File.Exists(NotePath(fixture, id)));
            string trashed = Path.Combine(fixture.Root, ".trash", id.ToString("D") + ".md");
            Assert.True(File.Exists(trashed));

            string after = File.ReadAllText(trashed);
            Assert.Contains("Body text.", after);
            Assert.Contains($"id: {id:D}", after);
            Assert.Contains("deletedAt:", after);
            Assert.NotEqual(before, after);

            NoteDocument? preview = await store.ReadTrashAsync(id);
            Assert.NotNull(preview);
            Assert.Equal("Body text.", preview!.Body);
        }
    }

    [Fact]
    public async Task OpeningAWritableVaultClearsLeftoverTempFiles()
    {
        VaultFixture fixture = new();
        using (fixture)
        {
            string leftover = Path.Combine(fixture.Root, ".tmp", "leftover.tmp-abcd1234");
            fixture.Write(".tmp/leftover.tmp-abcd1234", "stale");

            VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);

            Assert.Equal(VaultOpenStatus.Opened, opened.Status);
            Assert.False(File.Exists(leftover));
            Assert.True(Directory.Exists(Path.Combine(fixture.Root, ".tmp", ".cache")));
            Assert.True(Directory.Exists(Path.Combine(fixture.Root, ".tmp", ".downloads")));
        }
    }

    [Fact]
    public async Task AReadOnlyStoreStillReadsButRefusesEveryWrite()
    {
        VaultFixture fixture = new();
        using (fixture)
        {
            var readOnly = new LocalVaultStore(
                fixture.Root,
                new VaultMetadata("nopenote.vault", 1, Guid.NewGuid(), DateTimeOffset.UtcNow, Encrypted: false),
                new VaultCapabilities(Writable: false, AtomicRename: false, AdvisoryLock: false, CaseSensitive: false));

            NoteDocument? note = await readOnly.ReadNoteAsync(VaultFixture.NoteId);
            Assert.NotNull(note);
            Assert.False(readOnly.Capabilities.Writable);

            await Assert.ThrowsAsync<VaultReadOnlyException>(() => readOnly.CreateNoteAsync("nope", "body"));
            await Assert.ThrowsAsync<VaultReadOnlyException>(() => readOnly.UpdateNoteAsync(VaultFixture.NoteId, body: "nope"));
            await Assert.ThrowsAsync<VaultReadOnlyException>(() => readOnly.TrashNoteAsync(VaultFixture.NoteId));
        }
    }

    [Fact]
    public async Task ACancelledTokenStopsTheCallBeforeItTouchesDisk()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => store.CreateNoteAsync("never written", "body", cancellationToken: cancelled.Token));

            Assert.True(File.Exists(NotePath(fixture, VaultFixture.NoteId)));
            Assert.Single(Directory.EnumerateFiles(NotesDirectory(fixture), "*.md"));
        }
    }
}
