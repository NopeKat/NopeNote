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
/// 附件按内容寻址存放，同一张图粘两次只该占一份空间；
/// 名字算错就会和笔记里的引用对不上，等于图片丢失。
/// </summary>
public class AttachmentWriteTests
{
    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    private static string ExpectedHash(string text)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static string AttachmentPath(VaultFixture fixture, string name)
        => Path.Combine(fixture.Root, ".vault", "atts", name);

    [Fact]
    public async Task ASavedAttachmentIsNamedAfterItsHash()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            AttachmentWriteResult result = await store.SaveAttachmentAsync(Bytes("png bytes"), "png");

            Assert.True(result.Created);
            Assert.Equal(ExpectedHash("png bytes"), result.Sha256);
            Assert.Equal($"{result.Sha256}.png", result.Name);
            Assert.Equal($"../atts/{result.Name}", result.Reference);
            Assert.True(File.Exists(AttachmentPath(fixture, result.Name)));
        }
    }

    [Fact]
    public async Task TheSameBytesAreStoredOnlyOnce()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            AttachmentWriteResult first = await store.SaveAttachmentAsync(Bytes("same bytes"), "png");
            AttachmentWriteResult second = await store.SaveAttachmentAsync(Bytes("same bytes"), "png");

            Assert.True(first.Created);
            Assert.False(second.Created);
            Assert.Equal(first.Name, second.Name);
            Assert.Single(Directory.EnumerateFiles(Path.Combine(fixture.Root, ".vault", "atts")));
        }
    }

    [Theory]
    [InlineData(".PNG", "png")]
    [InlineData("JPG", "jpg")]
    [InlineData("tar.gz", "targz")]
    [InlineData("", "bin")]
    [InlineData("!!!", "bin")]
    public async Task TheSuffixIsCleanedIntoLowercaseLetters(string extension, string expected)
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            AttachmentWriteResult result = await store.SaveAttachmentAsync(Bytes("content " + expected), extension);

            Assert.EndsWith($".{expected}", result.Name);
            Assert.Equal($"{result.Sha256}.{expected}", result.Name);
        }
    }

    [Fact]
    public async Task AVeryLongSuffixIsTruncated()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            AttachmentWriteResult result = await store.SaveAttachmentAsync(Bytes("long ext"), "abcdefghijklmnop");

            Assert.EndsWith(".abcdefghijkl", result.Name);
        }
    }

    [Fact]
    public async Task DifferentBytesWithTheSameSuffixCoexist()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            AttachmentWriteResult first = await store.SaveAttachmentAsync(Bytes("one"), "png");
            AttachmentWriteResult second = await store.SaveAttachmentAsync(Bytes("two"), "png");

            Assert.NotEqual(first.Name, second.Name);
            Assert.True(first.Created);
            Assert.True(second.Created);
            Assert.Equal(2, Directory.EnumerateFiles(Path.Combine(fixture.Root, ".vault", "atts")).Count());
        }
    }

    [Fact]
    public async Task NoTempFileSurvivesTheSave()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            await store.SaveAttachmentAsync(Bytes("temp check"), "png");
            await store.SaveAttachmentAsync(Bytes("temp check"), "png");

            Assert.Empty(Directory.EnumerateFiles(Path.Combine(fixture.Root, ".tmp"), "*", SearchOption.AllDirectories));
        }
    }

    [Fact]
    public async Task ACancelledTokenLeavesNoHalfWrittenFile()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => store.SaveAttachmentAsync(Bytes("never saved"), "png", cancelled.Token));

            Assert.Empty(Directory.EnumerateFiles(Path.Combine(fixture.Root, ".vault", "atts")));
            Assert.Empty(Directory.EnumerateFiles(Path.Combine(fixture.Root, ".tmp"), "*", SearchOption.AllDirectories));
        }
    }

    [Fact]
    public async Task AnEmptyAttachmentIsStillStored()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            AttachmentWriteResult result = await store.SaveAttachmentAsync(new MemoryStream(), "txt");

            Assert.True(result.Created);
            Assert.Equal(0, new FileInfo(AttachmentPath(fixture, result.Name)).Length);
        }
    }
}
