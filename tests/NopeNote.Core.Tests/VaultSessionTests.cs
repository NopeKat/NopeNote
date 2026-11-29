using NopeNote.Core.Vault;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 会话层决定“一个目录到底能不能当仓库用”，这一步判断错了，
/// 上层要么把空目录当仓库读，要么在没有仓库时照常写盘。
/// </summary>
public class VaultSessionTests
{
    private static string NewPath() => Path.Combine(
        Path.GetTempPath(),
        "nopenote-session-" + Guid.NewGuid().ToString("N"));

    private static VaultSession NewSession(string path, List<string>? warnings = null)
        => new(new VaultSessionOptions
        {
            VaultPath = path,
            DeviceId = "test-device",
            Warn = warning => warnings?.Add(warning),
        });

    /// <summary>新建的仓库自带隐藏文件与 git 目录，直接递归删会因属性被拒。</summary>
    private static void Cleanup(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        foreach (string entry in Directory.EnumerateFileSystemEntries(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(entry, FileAttributes.Normal);
        }

        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (Exception exception) when (attempt < 4 && exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
        }
    }

    [Fact]
    public async Task AnEmptyDirectoryBecomesAReadyVault()
    {
        string path = NewPath();
        Directory.CreateDirectory(path);
        try
        {
            VaultSession session = NewSession(path);

            VaultOpenResult result = await session.OpenAsync();

            Assert.Equal(VaultOpenStatus.Opened, result.Status);
            Assert.True(session.IsWritable);
            Assert.True(File.Exists(Path.Combine(path, VaultLayout.MarkerFileName)));
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public async Task AMissingDirectoryIsCreatedRatherThanRejected()
    {
        string path = NewPath();
        try
        {
            VaultSession session = NewSession(path);

            VaultOpenResult result = await session.OpenAsync();

            Assert.Equal(VaultOpenStatus.Opened, result.Status);
            Assert.True(Directory.Exists(path));
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public async Task AForeignDirectoryIsNotSilentlyClaimed()
    {
        string path = NewPath();
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "keep.txt"), "not a vault");
        try
        {
            VaultSession session = NewSession(path);

            VaultOpenResult result = await session.OpenAsync();

            Assert.NotEqual(VaultOpenStatus.Opened, result.Status);
            Assert.Null(session.Store);
            Assert.False(session.IsWritable);
            Assert.False(File.Exists(Path.Combine(path, VaultLayout.MarkerFileName)));
            Assert.True(File.Exists(Path.Combine(path, "keep.txt")));
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public async Task OpeningTwiceYieldsTheSameResultOnce()
    {
        string path = NewPath();
        try
        {
            VaultSession session = NewSession(path);

            VaultOpenResult first = await session.OpenAsync();
            VaultOpenResult second = await session.OpenAsync();

            Assert.Same(first, second);
            Assert.Same(first.Store, session.Store);
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public async Task FlushingBeforeOpenIsHarmless()
    {
        VaultSession session = NewSession(NewPath());

        bool flushed = await session.FlushAsync(TimeSpan.FromSeconds(1));

        Assert.True(flushed);
    }

    [Fact]
    public async Task DiagnosingBeforeOpenReportsNothing()
    {
        VaultSession session = NewSession(NewPath());

        Assert.Null(await session.DiagnoseAsync());
    }

    [Fact]
    public async Task DiagnosingAHealthyVaultIsCleanAndCached()
    {
        string path = NewPath();
        try
        {
            VaultSession session = NewSession(path);
            await session.OpenAsync();

            VaultValidationReport first = (await session.DiagnoseAsync())!;
            VaultValidationReport second = (await session.DiagnoseAsync())!;

            Assert.True(first.IsValid);
            Assert.Empty(first.Issues);
            Assert.Same(first, second);
        }
        finally
        {
            Cleanup(path);
        }
    }

    /// <summary>打开只认标记与读写探测，结构是否完整留给诊断报告，两者不能混为一谈。</summary>
    [Fact]
    public async Task AMissingDirectoryStillOpensButShowsUpInDiagnostics()
    {
        string path = NewPath();
        try
        {
            VaultSession seed = NewSession(path);
            Assert.True((await seed.OpenAsync()).IsOpened);

            string todos = Path.Combine(path, ".vault", "todos");
            Directory.Delete(todos, recursive: true);
            File.WriteAllText(todos, "a file where a directory should be");

            VaultSession session = NewSession(path);

            VaultOpenResult result = await session.OpenAsync();
            VaultValidationReport report = (await session.DiagnoseAsync())!;

            Assert.Equal(VaultOpenStatus.Opened, result.Status);
            Assert.False(report.IsValid);
            Assert.True(report.Contains("MISSING_DIR"));
            Assert.Contains(report.Issues, issue => issue.RelativePath == ".vault/todos");
        }
        finally
        {
            Cleanup(path);
        }
    }
}

