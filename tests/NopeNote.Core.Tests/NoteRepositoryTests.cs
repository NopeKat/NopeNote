using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteRepositoryTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    [Fact]
    public async Task LoadBuildsSummaryNotesAndConfiguresTheIndex()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        FakeIndex index = new();

        IReadOnlyList<Note> notes = await NoteRepository.LoadAsync(store, index, Display);

        Note note = Assert.Single(notes);
        Assert.False(note.IsBodyLoaded);
        Assert.Equal("Sample note", note.DisplayTitle);
        Assert.Equal(fixture.Root, index.ConfiguredRoot);
        Assert.Equal(1, index.ConfiguredCount);
        Assert.Equal(1, index.PruneCalls);
        Assert.Equal(1, index.SaveCalls);
    }

    [Fact]
    public async Task EnsureBodyReadsTheBodyAndRemembersIt()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        FakeIndex index = new();

        Note note = Assert.Single(await NoteRepository.LoadAsync(store, index, Display));

        await NoteRepository.EnsureBodyAsync(note, store);

        Assert.True(note.IsBodyLoaded);
        Assert.Contains("Body text.", note.Text, StringComparison.Ordinal);
        Assert.Equal("工作, 周会", string.Join(", ", note.Tags));
        Assert.NotNull(index.TryGetBody(note.Id, note.Updated));
    }

    [Fact]
    public async Task SaveWithoutLoadedBodyWritesNothing()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        FakeIndex index = new();

        Note note = Assert.Single(await NoteRepository.LoadAsync(store, index, Display));
        note.Text = "overwrite attempt";

        await NoteRepository.SaveAsync(note, store);

        NoteDocument? document = await store.ReadNoteAsync(note.Id);
        Assert.NotNull(document);
        Assert.Contains("Body text.", document!.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("overwrite attempt", document.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveWritesAnLoadedDirtyBody()
    {
        using VaultFixture fixture = new();
        IVaultStore store = await OpenAsync(fixture);
        FakeIndex index = new();

        Note note = Assert.Single(await NoteRepository.LoadAsync(store, index, Display));
        await NoteRepository.EnsureBodyAsync(note, store);

        note.Text = "new body";

        await NoteRepository.SaveAsync(note, store);

        NoteDocument? document = await store.ReadNoteAsync(note.Id);
        Assert.NotNull(document);
        Assert.Contains("new body", document!.Body, StringComparison.Ordinal);
        Assert.False(note.HasUnsavedChanges);
    }

    [Fact]
    public void CreateDraftKeepsTheFolderAndStartsEmpty()
    {
        Note note = NoteRepository.CreateDraft(Display, "Work/Ideas");

        Assert.True(note.IsDraft);
        Assert.Equal("Work/Ideas", note.Folder);
        Assert.True(note.HasFolder);
        Assert.Equal("Untitled", note.DisplayTitle);
    }

    private static async Task<IVaultStore> OpenAsync(VaultFixture fixture)
    {
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        Assert.NotNull(opened.Store);
        return opened.Store!;
    }

    private sealed class FakeIndex : INoteIndex
    {
        private readonly Dictionary<(Guid Id, DateTimeOffset Updated), (string Body, string Hash)> _cache = new();

        public string? ConfiguredRoot { get; private set; }

        public int ConfiguredCount { get; private set; }

        public int PruneCalls { get; private set; }

        public int SaveCalls { get; private set; }

        public void Configure(string vaultRoot, int noteCount)
        {
            ConfiguredRoot = vaultRoot;
            ConfiguredCount = noteCount;
        }

        public void Prune(HashSet<Guid> keep) => PruneCalls++;

        public Task SaveAsync()
        {
            SaveCalls++;
            return Task.CompletedTask;
        }

        public string? TryGetBody(Guid id, DateTimeOffset updated)
            => _cache.TryGetValue((id, updated), out (string Body, string Hash) row) ? row.Body : null;

        public string? TryGetContentHash(Guid id, DateTimeOffset updated)
            => _cache.TryGetValue((id, updated), out (string Body, string Hash) row) ? row.Hash : null;

        public void Remember(Guid id, DateTimeOffset updated, string body, string contentHash)
            => _cache[(id, updated)] = (body, contentHash);
    }

    private sealed class FakeDisplayText : INoteDisplayText
    {
        public string Untitled => "Untitled";

        public string Broken => "Broken";

        public string Unreadable => "Unreadable";

        public string SelectionCheckName => "Select note";
    }
}
