using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 回收站走的是仓库公开接口：丢弃、列出、读回、恢复、彻底删除。
/// 顺带钉住 deletedAt 的排序与“不可读、损坏也不让整份列表失败”的约定。
/// </summary>
public class TrashFlowTests
{
    private static async Task<(VaultFixture Fixture, IVaultStore Store, Guid Id)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!, VaultFixture.NoteId);
    }

    [Fact]
    public async Task TrashingMovesTheNoteOutOfTheList()
    {
        (VaultFixture fixture, IVaultStore store, Guid id) = await OpenAsync();
        using (fixture)
        {
            await store.TrashNoteAsync(id);

            Assert.Null(await store.ReadNoteAsync(id));
            TrashNoteSummary item = Assert.Single(await store.ListTrashAsync());
            Assert.Equal(id, item.Id);
            Assert.True(item.IsAvailable);
        }
    }

    [Fact]
    public async Task TrashedNoteKeepsItsBodyForPreview()
    {
        (VaultFixture fixture, IVaultStore store, Guid id) = await OpenAsync();
        using (fixture)
        {
            await store.TrashNoteAsync(id);

            NoteDocument? document = await store.ReadTrashAsync(id);

            Assert.NotNull(document);
            Assert.Equal("Body text.", document!.Body);
            Assert.Equal("Sample note", document.Summary.Title);
        }
    }

    [Fact]
    public async Task RestoringBringsTheNoteBackOnce()
    {
        (VaultFixture fixture, IVaultStore store, Guid id) = await OpenAsync();
        using (fixture)
        {
            await store.TrashNoteAsync(id);

            await store.RestoreNoteAsync(id);

            NoteDocument? restored = await store.ReadNoteAsync(id);
            Assert.NotNull(restored);
            Assert.Equal("Body text.", restored!.Body);
            Assert.Empty(await store.ListTrashAsync());
        }
    }

    [Fact]
    public async Task RestoringSomethingThatIsNotTrashedReportsTheMissingNote()
    {
        (VaultFixture fixture, IVaultStore store, _) = await OpenAsync();
        using (fixture)
        {
            await Assert.ThrowsAsync<VaultNoteNotFoundException>(
                () => store.RestoreNoteAsync(Guid.NewGuid()));
        }
    }

    [Fact]
    public async Task PurgingRemovesTheNoteAndItsHistory()
    {
        (VaultFixture fixture, IVaultStore store, Guid id) = await OpenAsync();
        using (fixture)
        {
            await store.UpdateNoteAsync(id, body: "second body");
            await store.TrashNoteAsync(id);

            await store.PurgeNoteAsync(id);

            Assert.Null(await store.ReadNoteAsync(id));
            Assert.Null(await store.ReadTrashAsync(id));
            Assert.Empty(await store.ListTrashAsync());
            Assert.Empty(await store.ListHistoryAsync(id));
        }
    }

    [Fact]
    public async Task PurgingSomethingThatIsGoneReportsTheMissingNote()
    {
        (VaultFixture fixture, IVaultStore store, _) = await OpenAsync();
        using (fixture)
        {
            await Assert.ThrowsAsync<VaultNoteNotFoundException>(
                () => store.PurgeNoteAsync(Guid.NewGuid()));
        }
    }

    [Fact]
    public async Task TheNewestTrashedNoteIsListedFirst()
    {
        (VaultFixture fixture, IVaultStore store, Guid first) = await OpenAsync();
        using (fixture)
        {
            NoteDocument created = await store.CreateNoteAsync("Second", "another body");
            Guid second = created.Summary.Id;

            await store.TrashNoteAsync(first);
            // deletedAt 只到秒，两篇在同秒内丢弃时排序无从分辨。
            await Task.Delay(1100);
            await store.TrashNoteAsync(second);

            var listed = await store.ListTrashAsync();

            Assert.Equal(2, listed.Count);
            Assert.Equal(second, listed[0].Id);
            Assert.Equal(first, listed[1].Id);
        }
    }
}
