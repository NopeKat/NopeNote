using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteSearchIndexTests : IDisposable
{
    private readonly string _cache = Path.Combine(
        Path.GetTempPath(),
        "nopenote-index-" + Guid.NewGuid().ToString("N"));

    private static string VaultRoot => Path.Combine(Path.GetTempPath(), "nopenote-vault");

    [Fact]
    public void NetworkSharesAreTreatedAsSlowStorage()
    {
        Assert.True(NoteSearchIndex.IsNetworkPath(@"\\server\share"));
        Assert.False(NoteSearchIndex.IsNetworkPath(@"C:\Vault"));
        Assert.False(NoteSearchIndex.IsNetworkPath(string.Empty));
    }

    [Fact]
    public void SmallLocalVaultsStayDisabled()
    {
        NoteSearchIndex index = new(_cache);
        index.Configure(VaultRoot, NoteSearchIndex.NoteThreshold);

        Assert.False(index.IsEnabled);
        Assert.Null(index.TryGetBody(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void EnabledIndexOnlyReturnsBodiesForTheSameUpdatedStamp()
    {
        NoteSearchIndex index = new(_cache);
        index.Configure(VaultRoot, NoteSearchIndex.NoteThreshold + 1);
        Guid id = Guid.NewGuid();
        DateTimeOffset updated = DateTimeOffset.UtcNow;

        index.Remember(id, updated, "body", "hash");

        Assert.True(index.IsEnabled);
        Assert.Equal("body", index.TryGetBody(id, updated));
        Assert.Equal("hash", index.TryGetContentHash(id, updated));
        Assert.Null(index.TryGetBody(id, updated.AddSeconds(1)));
    }

    [Fact]
    public async Task EntriesSurviveAColdStart()
    {
        Guid id = Guid.NewGuid();
        DateTimeOffset updated = DateTimeOffset.UtcNow;
        NoteSearchIndex first = new(_cache);
        first.Configure(VaultRoot, NoteSearchIndex.NoteThreshold + 1);
        first.Remember(id, updated, "first body", "first hash");
        await first.SaveAsync();

        NoteSearchIndex second = new(_cache);
        second.Configure(VaultRoot, NoteSearchIndex.NoteThreshold + 1);

        Assert.Equal("first body", second.TryGetBody(id, updated));
        Assert.Equal("first hash", second.TryGetContentHash(id, updated));
    }

    [Fact]
    public void PruneDropsNotesThatNoLongerExist()
    {
        NoteSearchIndex index = new(_cache);
        index.Configure(VaultRoot, NoteSearchIndex.NoteThreshold + 1);
        Guid kept = Guid.NewGuid();
        Guid dropped = Guid.NewGuid();
        DateTimeOffset updated = DateTimeOffset.UtcNow;
        index.Remember(kept, updated, "keep", "kh");
        index.Remember(dropped, updated, "drop", "dh");

        index.Prune(new HashSet<Guid> { kept });

        Assert.NotNull(index.TryGetBody(kept, updated));
        Assert.Null(index.TryGetBody(dropped, updated));
    }

    [Fact]
    public void SwitchingVaultsForgetsTheOldEntries()
    {
        NoteSearchIndex index = new(_cache);
        index.Configure(VaultRoot, NoteSearchIndex.NoteThreshold + 1);
        Guid id = Guid.NewGuid();
        DateTimeOffset updated = DateTimeOffset.UtcNow;
        index.Remember(id, updated, "body", "hash");

        index.Configure(Path.Combine(Path.GetTempPath(), "nopenote-vault-two"), 10);
        index.Configure(VaultRoot, NoteSearchIndex.NoteThreshold + 1);

        Assert.Null(index.TryGetBody(id, updated));
    }

    public void Dispose()
    {
        if (!Directory.Exists(_cache))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(_cache, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_cache, recursive: true);
    }
}
