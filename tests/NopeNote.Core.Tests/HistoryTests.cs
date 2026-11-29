using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 历史和别的功能不一样：它存的是用户以为已经丢掉的内容。
/// 快照该存的时候没存、或者被当成另一个文件读出来，都是真正的数据损失。
/// </summary>
public class HistoryTests
{
    private static string RelativeNotePath(Guid id) => $".vault/notes/{id:D}.md";

    private static string HistoryDirectory(VaultFixture fixture, Guid id)
        => Path.Combine(fixture.Root, ".history", id.ToString("D"));

    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    [Fact]
    public async Task TheFirstEditKeepsTheRevisionItReplaced()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;

            await store.UpdateNoteAsync(id, body: "rewritten");

            IReadOnlyList<VaultSnapshotInfo> snapshots = await store.ListHistoryAsync(id);

            VaultSnapshotInfo snapshot = Assert.Single(snapshots);
            Assert.EndsWith(".md", snapshot.Name);
            Assert.Equal($".history/{id:D}/{snapshot.Name}", snapshot.RelativePath);

            NoteDocument? old = await store.ReadHistoryAsync(id, snapshot.Name);
            Assert.NotNull(old);
            Assert.Equal("Body text.", old!.Body);
            Assert.Equal("Sample note", old.Summary.Title);
        }
    }

    [Fact]
    public async Task ASecondEditInsideTheWindowDoesNotAddAnotherSnapshot()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;

            await store.UpdateNoteAsync(id, body: "first rewrite");
            await store.UpdateNoteAsync(id, body: "second rewrite");

            Assert.Single(await store.ListHistoryAsync(id));
        }
    }

    [Fact]
    public async Task AnEditAfterTheWindowAddsAnotherSnapshot()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            fixture.Write(
                $".history/{id:D}/20200101T000000Z.md",
                fixture.NoteText(id, body: "ancient body"));

            await store.UpdateNoteAsync(id, body: "today's rewrite");

            IReadOnlyList<VaultSnapshotInfo> snapshots = await store.ListHistoryAsync(id);

            Assert.Equal(2, snapshots.Count);
            Assert.Equal("20200101T000000Z.md", snapshots[0].Name);
            Assert.True(snapshots[1].TakenAt > snapshots[0].TakenAt);
        }
    }

    [Fact]
    public async Task RewritingTheSameTextAgainDoesNotDuplicateTheSnapshot()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            fixture.Write(
                $".history/{id:D}/20200101T000000Z.md",
                File.ReadAllText(Path.Combine(fixture.Root, RelativeNotePath(id).Replace('/', Path.DirectorySeparatorChar))));

            await store.UpdateNoteAsync(id, body: "a real rewrite");

            Assert.Single(await store.ListHistoryAsync(id));
        }
    }

    [Fact]
    public async Task AskingForASnapshotThatNeverExistedReturnsNothing()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;

            Assert.Null(await store.ReadHistoryAsync(id, "20200102T000000Z.md"));
        }
    }

    [Theory]
    [InlineData("note.md")]
    [InlineData("2020-01-01.md")]
    [InlineData("../escape.md")]
    [InlineData("sub/20200101T000000Z.md")]
    public async Task SnapshotNamesThatAreNotSnapshotsAreRejected(string name)
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            await Assert.ThrowsAsync<VaultFormatException>(
                () => store.ReadHistoryAsync(VaultFixture.NoteId, name));
        }
    }

    [Fact]
    public async Task FilesThatAreNotSnapshotsAreLeftOutOfTheList()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            fixture.Write($".history/{id:D}/README.md", "not a snapshot");
            fixture.Write($".history/{id:D}/notes.txt", "not a snapshot either");
            fixture.Write($".history/{id:D}/20200101T000000Z.md", fixture.NoteText(id, body: "old"));

            IReadOnlyList<VaultSnapshotInfo> snapshots = await store.ListHistoryAsync(id);

            Assert.Single(snapshots);
            Assert.Equal("20200101T000000Z.md", snapshots[0].Name);
        }
    }

    [Fact]
    public async Task ANoteThatWasNeverEditedHasNoHistory()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Assert.Empty(await store.ListHistoryAsync(Guid.NewGuid()));
            Assert.False(Directory.Exists(HistoryDirectory(fixture, Guid.NewGuid())));
        }
    }
}
