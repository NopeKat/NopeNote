using NopeNote.Core.Vault;
using System.IO;
using System.Linq;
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
}
