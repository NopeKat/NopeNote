using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 写笔记这条路上最贵的错误是覆盖别人刚写的内容，所以冲突判定和
/// “冲突时原文不动、本地内容另存副本”这两件事必须逐条钉住。
/// </summary>
public class NoteWriteTests
{
    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    [Fact]
    public async Task CreateWritesAReadableNote()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            NoteDocument created = await store.CreateNoteAsync(
                "Fresh",
                "first line",
                tags: new[] { "work" },
                pinned: true,
                folder: "Plans");

            NoteDocument? read = await store.ReadNoteAsync(created.Summary.Id);

            Assert.NotNull(read);
            Assert.Equal("Fresh", read!.Summary.Title);
            Assert.Equal(new[] { "work" }, read.Summary.Tags);
            Assert.True(read.Summary.Pinned);
            Assert.Equal("Plans", read.Summary.Folder);
            Assert.Equal("first line", read.Body);
            Assert.NotEqual(string.Empty, read.ContentHash);
        }
    }

    [Fact]
    public async Task CreateNeverLeavesUpdatedBeforeCreated()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            DateTimeOffset future = new(DateTimeOffset.UtcNow.AddHours(2).UtcTicks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero);

            NoteDocument created = await store.CreateNoteAsync("Future", "body", createdAt: future);

            Assert.True(created.Summary.Updated >= created.Summary.Created);
            Assert.Equal(future, created.Summary.Created);
        }
    }

    [Fact]
    public async Task UpdateKeepsEveryFieldItWasNotGiven()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;

            NoteDocument updated = await store.UpdateNoteAsync(id, body: "new body");

            Assert.Equal("new body", updated.Body);
            Assert.Equal("Sample note", updated.Summary.Title);
            Assert.Equal(new[] { "工作", "周会" }, updated.Summary.Tags);
            Assert.Equal("2026-11-21T09:00:00Z", updated.Summary.Created.ToString("yyyy-MM-ddTHH:mm:ssZ"));
        }
    }

    [Fact]
    public async Task UpdateAlwaysMovesTheTimestampForward()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            NoteDocument before = (await store.ReadNoteAsync(id))!;

            NoteDocument after = await store.UpdateNoteAsync(id, body: "again");

            Assert.True(after.Summary.Updated > before.Summary.Updated);
        }
    }

    [Fact]
    public async Task UpdateOnAMissingNoteReportsIt()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            await Assert.ThrowsAsync<VaultNoteNotFoundException>(
                () => store.UpdateNoteAsync(Guid.NewGuid(), body: "x"));
        }
    }

    [Fact]
    public async Task AStaleExpectedTimestampKeepsTheFileAndWritesAConflictCopy()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            NoteDocument before = (await store.ReadNoteAsync(id))!;

            VaultConflictException conflict = await Assert.ThrowsAsync<VaultConflictException>(
                () => store.UpdateNoteAsync(
                    id,
                    body: "from the editor",
                    expectedUpdated: before.Summary.Updated.AddMinutes(-5)));

            Assert.StartsWith(".sync/conflicts/", conflict.ConflictPath);
            string absolute = Path.Combine(fixture.Root, conflict.ConflictPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(absolute));
            Assert.Contains("from the editor", File.ReadAllText(absolute));

            NoteDocument onDisk = (await store.ReadNoteAsync(id))!;
            Assert.Equal("Body text.", onDisk.Body);
        }
    }

    [Fact]
    public async Task AStaleExpectedHashAlsoConflictsEvenWhenTheStampMatches()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            NoteDocument before = (await store.ReadNoteAsync(id))!;

            await Assert.ThrowsAsync<VaultConflictException>(
                () => store.UpdateNoteAsync(
                    id,
                    body: "editor text",
                    expectedUpdated: before.Summary.Updated,
                    expectedHash: new string('0', 64)));
        }
    }

    [Fact]
    public async Task AMatchingHashAndStampLetsTheWriteThrough()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            NoteDocument before = (await store.ReadNoteAsync(id))!;

            NoteDocument updated = await store.UpdateNoteAsync(
                id,
                body: "editor text",
                expectedUpdated: before.Summary.Updated,
                expectedHash: before.ContentHash);

            Assert.Equal("editor text", updated.Body);
        }
    }

    [Fact]
    public async Task EveryWriteKeepsAHistorySnapshot()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;

            await store.UpdateNoteAsync(id, body: "one");
            await store.UpdateNoteAsync(id, body: "two");

            var snapshots = await store.ListHistoryAsync(id);

            Assert.NotEmpty(snapshots);
            Assert.All(snapshots, snapshot => Assert.NotEqual(string.Empty, snapshot.Name));
        }
    }

    [Fact]
    public async Task ConcurrentWritersWithTheSameStampLeaveOneWinnerAndOneCopy()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            NoteDocument before = (await store.ReadNoteAsync(id))!;

            await store.UpdateNoteAsync(id, body: "first writer", expectedUpdated: before.Summary.Updated);

            await Assert.ThrowsAsync<VaultConflictException>(
                () => store.UpdateNoteAsync(id, body: "second writer", expectedUpdated: before.Summary.Updated));

            NoteDocument onDisk = (await store.ReadNoteAsync(id))!;
            Assert.Equal("first writer", onDisk.Body);

            string[] copies = Directory.EnumerateFiles(
                Path.Combine(fixture.Root, ".sync", "conflicts")).ToArray();
            Assert.Single(copies);
            Assert.Contains("second writer", File.ReadAllText(copies[0]));
        }
    }
}
