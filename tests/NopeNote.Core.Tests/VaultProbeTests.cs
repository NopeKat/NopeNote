using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 探测只负责给出能力结论，顺带要把自己写的临时文件清干净。
/// 仓库模板本来就在 .tmp 下建了缓存目录，所以这里只看文件、不看目录。
/// </summary>
public class VaultProbeTests
{
    [Fact]
    public void ReportsAWritableFolderAndLeavesNoFilesBehind()
    {
        using VaultFixture fixture = new();

        VaultCapabilities capabilities = VaultProbe.Probe(fixture.Root);

        Assert.True(capabilities.Writable);
        string temp = Path.Combine(fixture.Root, ".tmp");
        Assert.True(Directory.Exists(temp));
        Assert.Empty(Directory.EnumerateFiles(temp));
    }

    [Fact]
    public void CreatesTheTempFolderWhenItIsMissing()
    {
        using VaultFixture fixture = new();
        string temp = Path.Combine(fixture.Root, ".tmp");
        if (Directory.Exists(temp))
        {
            Directory.Delete(temp, recursive: true);
        }

        VaultCapabilities capabilities = VaultProbe.Probe(fixture.Root);

        Assert.True(capabilities.Writable);
        Assert.True(Directory.Exists(temp));
        Assert.Empty(Directory.EnumerateFiles(temp));
    }

    [Fact]
    public void TwoProbesInARowDoNotCollide()
    {
        using VaultFixture fixture = new();

        VaultCapabilities first = VaultProbe.Probe(fixture.Root);
        VaultCapabilities second = VaultProbe.Probe(fixture.Root);

        Assert.True(first.Writable);
        Assert.True(second.Writable);
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(fixture.Root, ".tmp")));
    }

    [Fact]
    public async Task AProbeThatCannotWriteOpensTheVaultReadOnly()
    {
        using VaultFixture fixture = new();
        string temp = Path.Combine(fixture.Root, ".tmp");
        Directory.Delete(temp, recursive: true);
        File.WriteAllText(temp, "a file where the temp folder should be");

        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);

        Assert.Equal(VaultOpenStatus.ReadOnly, opened.Status);
        Assert.Equal(VaultProblem.ProbeFailed, opened.Problem);
        Assert.NotNull(opened.Store);
        Assert.False(opened.Store!.Capabilities.Writable);

        NoteDocument? readable = await opened.Store.ReadNoteAsync(VaultFixture.NoteId);
        Assert.NotNull(readable);
        await Assert.ThrowsAsync<VaultReadOnlyException>(
            () => opened.Store.CreateNoteAsync("blocked", "body"));
    }

    [Fact]
    public async Task AVaultFromANewerFormatOpensReadOnly()
    {
        using VaultFixture fixture = new();
        string marker = Path.Combine(fixture.Root, VaultLayout.MarkerFileName);
        File.WriteAllText(
            marker,
            File.ReadAllText(marker).Replace("\"formatVersion\": 1", "\"formatVersion\": 2"));

        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);

        Assert.Equal(VaultOpenStatus.ReadOnly, opened.Status);
        Assert.Equal(VaultProblem.FormatVersionTooNew, opened.Problem);
        Assert.False(opened.Store!.Capabilities.Writable);
    }

    [Fact]
    public async Task AnEncryptedMarkerKeepsTheVaultReadOnly()
    {
        using VaultFixture fixture = new();
        string marker = Path.Combine(fixture.Root, VaultLayout.MarkerFileName);
        File.WriteAllText(
            marker,
            File.ReadAllText(marker).Replace("\"encryption\": null", "\"encryption\": { \"scheme\": \"x\" }"));

        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);

        Assert.Equal(VaultOpenStatus.ReadOnly, opened.Status);
        Assert.Equal(VaultProblem.Encrypted, opened.Problem);
        Assert.False(opened.Store!.Capabilities.Writable);
    }

    [Fact]
    public async Task AMissingMarkerIsNotTreatedAsAVault()
    {
        using VaultFixture fixture = new();
        File.Delete(Path.Combine(fixture.Root, VaultLayout.MarkerFileName));

        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);

        Assert.Equal(VaultOpenStatus.NotAVault, opened.Status);
        Assert.Equal(VaultProblem.FormatInvalid, opened.Problem);
        Assert.Null(opened.Store);
    }
}

