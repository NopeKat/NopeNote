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
/// 旧笔记导入是升级路径上的一次性动作。它读的是用户的老文件，
/// 只该读、不该改，正文和时间都要尽量原样带过来。
/// </summary>
public class LegacyImportTests
{
    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    private static string NewLegacyDirectory()
        => Path.Combine(Path.GetTempPath(), "nopenote-legacy-" + Guid.NewGuid().ToString("N"));

    private static void Cleanup(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private static async Task<List<NoteSummary>> NotesAsync(IVaultStore store)
        => (await store.ScanNotesAsync()).Notes
            .Where(note => note.Id != VaultFixture.NoteId)
            .ToList();

    private static async Task<NoteDocument> ReadByTitleAsync(IVaultStore store, string title)
    {
        NoteSummary summary = Assert.Single(
            (await store.ScanNotesAsync()).Notes,
            note => note.Title == title);
        return (await store.ReadNoteAsync(summary.Id))!;
    }

    [Fact]
    public async Task AMissingSourceDirectoryImportsNothing()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            int imported = await LegacyNotesImporter.ImportAsync(store, NewLegacyDirectory());

            Assert.Equal(0, imported);
            Assert.Empty(await NotesAsync(store));
        }
    }

    [Fact]
    public async Task EveryTxtFileBecomesOneNote()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string source = NewLegacyDirectory();
            Directory.CreateDirectory(source);
            try
            {
                File.WriteAllText(Path.Combine(source, "first.txt"), "first body");
                File.WriteAllText(Path.Combine(source, "second.txt"), "second body");

                int imported = await LegacyNotesImporter.ImportAsync(store, source);

                Assert.Equal(2, imported);
                List<NoteSummary> notes = await NotesAsync(store);
                Assert.Equal(2, notes.Count);
                Assert.Contains(notes, note => note.Title == "first body");
                Assert.Contains(notes, note => note.Title == "second body");
            }
            finally
            {
                Cleanup(source);
            }
        }
    }

    [Fact]
    public async Task OnlyTopLevelTxtFilesAreRead()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string source = NewLegacyDirectory();
            Directory.CreateDirectory(Path.Combine(source, "nested"));
            try
            {
                File.WriteAllText(Path.Combine(source, "keep.txt"), "kept");
                File.WriteAllText(Path.Combine(source, "skip.md"), "not imported");
                File.WriteAllText(Path.Combine(source, "nested", "deep.txt"), "not imported either");

                int imported = await LegacyNotesImporter.ImportAsync(store, source);

                Assert.Equal(1, imported);
                Assert.Single(await NotesAsync(store));
            }
            finally
            {
                Cleanup(source);
            }
        }
    }

    [Fact]
    public async Task WindowsLineEndingsBecomePlainNewlines()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string source = NewLegacyDirectory();
            Directory.CreateDirectory(source);
            try
            {
                string raw = "line one\r\nline two\rline three\nline four";
                File.WriteAllText(Path.Combine(source, "mixed.txt"), raw, new UTF8Encoding(false));

                await LegacyNotesImporter.ImportAsync(store, source);

                NoteDocument document = await ReadByTitleAsync(store, "line one");

                Assert.Equal("line one\nline two\nline three\nline four", document.Body);
                Assert.DoesNotContain("\r", document.Body);
            }
            finally
            {
                Cleanup(source);
            }
        }
    }

    [Fact]
    public async Task TheOriginalTimestampsAreCarriedOver()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string source = NewLegacyDirectory();
            Directory.CreateDirectory(source);
            try
            {
                string path = Path.Combine(source, "dated.txt");
                File.WriteAllText(path, "dated body");
                DateTime created = new(2021, 3, 4, 5, 6, 7, DateTimeKind.Utc);
                DateTime updated = new(2022, 7, 8, 9, 10, 11, DateTimeKind.Utc);
                File.SetCreationTimeUtc(path, created);
                File.SetLastWriteTimeUtc(path, updated);

                await LegacyNotesImporter.ImportAsync(store, source);

                NoteSummary summary = Assert.Single(await NotesAsync(store));
                Assert.Equal(created, summary.Created.UtcDateTime);
                Assert.Equal(updated, summary.Updated.UtcDateTime);
            }
            finally
            {
                Cleanup(source);
            }
        }
    }

    [Fact]
    public async Task AnEmptyFileStillBecomesANote()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string source = NewLegacyDirectory();
            Directory.CreateDirectory(source);
            try
            {
                File.WriteAllText(Path.Combine(source, "empty.txt"), string.Empty);

                int imported = await LegacyNotesImporter.ImportAsync(store, source);

                Assert.Equal(1, imported);
                NoteSummary summary = Assert.Single(await NotesAsync(store));
                NoteDocument document = (await store.ReadNoteAsync(summary.Id))!;
                Assert.Equal(string.Empty, document.Body);
            }
            finally
            {
                Cleanup(source);
            }
        }
    }

    [Fact]
    public async Task TheSourceFilesAreLeftUntouched()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string source = NewLegacyDirectory();
            Directory.CreateDirectory(source);
            try
            {
                string path = Path.Combine(source, "original.txt");
                File.WriteAllText(path, "please keep me");
                DateTime stamp = new(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
                File.SetLastWriteTimeUtc(path, stamp);

                await LegacyNotesImporter.ImportAsync(store, source);

                Assert.True(File.Exists(path));
                Assert.Equal("please keep me", File.ReadAllText(path));
                Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
            }
            finally
            {
                Cleanup(source);
            }
        }
    }

    [Fact]
    public async Task ImportingTwiceMakesTwoCopiesWhenTheCallerDoesNotGuard()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string source = NewLegacyDirectory();
            Directory.CreateDirectory(source);
            try
            {
                File.WriteAllText(Path.Combine(source, "once.txt"), "same old note");

                await LegacyNotesImporter.ImportAsync(store, source);
                await LegacyNotesImporter.ImportAsync(store, source);

                Assert.Equal(2, (await NotesAsync(store)).Count);
            }
            finally
            {
                Cleanup(source);
            }
        }
    }
}
