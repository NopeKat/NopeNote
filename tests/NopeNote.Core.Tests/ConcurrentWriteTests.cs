using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 所有写盘都过同一道闸门，但界面会同时发起保存、扫描和附件上传。
/// 这里要证明的是：并发只是排队，不会丢内容、不会读到半截文件。
/// </summary>
public class ConcurrentWriteTests
{
    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    [Fact]
    public async Task ParallelUpdatesToDifferentNotesAllLand()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            const int Count = 12;
            var ids = new List<Guid>();
            for (int i = 0; i < Count; i++)
            {
                ids.Add((await store.CreateNoteAsync($"note {i}", "start")).Summary.Id);
            }

            await Task.WhenAll(ids.Select((id, i) =>
                store.UpdateNoteAsync(id, body: $"body {i}")));

            for (int i = 0; i < Count; i++)
            {
                NoteDocument document = (await store.ReadNoteAsync(ids[i]))!;
                Assert.Equal($"body {i}", document.Body);
                Assert.Equal($"note {i}", document.Summary.Title);
            }
        }
    }

    [Fact]
    public async Task ParallelCreatesProduceDistinctReadableNotes()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            const int Count = 15;

            NoteDocument[] created = await Task.WhenAll(
                Enumerable.Range(0, Count)
                    .Select(i => store.CreateNoteAsync($"parallel {i}", $"body {i}")));

            Assert.Equal(Count, created.Select(note => note.Summary.Id).Distinct().Count());
            Assert.Equal(Count + 1, (await store.ScanNotesAsync()).Notes.Count);

            foreach (NoteDocument note in created)
            {
                Assert.NotNull(await store.ReadNoteAsync(note.Summary.Id));
            }
        }
    }

    [Fact]
    public async Task ReadersNeverSeeAPartiallyWrittenNote()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;

            Task writer = Task.Run(async () =>
            {
                for (int i = 0; i < 15; i++)
                {
                    await store.UpdateNoteAsync(id, body: new string('w', 2000 + i));
                }
            });

            Task reader = Task.Run(async () =>
            {
                for (int i = 0; i < 15; i++)
                {
                    NoteDocument? document = await store.ReadNoteAsync(id);
                    Assert.NotNull(document);
                    Assert.False(string.IsNullOrEmpty(document!.Summary.Title));
                    Assert.All((await store.ScanNotesAsync()).Notes, note => Assert.NotEqual(Guid.Empty, note.Id));
                }
            });

            await Task.WhenAll(writer, reader);

            NoteDocument final = (await store.ReadNoteAsync(id))!;
            Assert.StartsWith("wwww", final.Body);
        }
    }

    [Fact]
    public async Task ParallelSavesOfTheSameBytesStoreOneFile()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            const int Count = 6;

            AttachmentWriteResult[] results = await Task.WhenAll(
                Enumerable.Range(0, Count).Select(_ => store.SaveAttachmentAsync(
                    new MemoryStream(Encoding.UTF8.GetBytes("shared picture")),
                    "png")));

            Assert.Single(results.Select(result => result.Name).Distinct());
            Assert.Single(results, result => result.Created);
            Assert.Single(Directory.EnumerateFiles(Path.Combine(fixture.Root, ".vault", "atts")));
        }
    }

    [Fact]
    public async Task BatchedTrashAndRestoreStayConsistent()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            const int Count = 8;
            var ids = new List<Guid>();
            for (int i = 0; i < Count; i++)
            {
                ids.Add((await store.CreateNoteAsync($"batch {i}", "body")).Summary.Id);
            }

            await Task.WhenAll(ids.Select(id => store.TrashNoteAsync(id)));
            Assert.Equal(Count, (await store.ListTrashAsync()).Count);

            await Task.WhenAll(ids.Select(id => store.RestoreNoteAsync(id)));
            Assert.Empty(await store.ListTrashAsync());
            Assert.Equal(Count + 1, (await store.ScanNotesAsync()).Notes.Count);
        }
    }
}
