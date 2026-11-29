using NopeNote.Core.Vault;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 本地版本历史是用户以为“丢了还能找回来”的那一层。这里跑真实的 git，
/// 验证初始化后历史可用、仓库坏掉时能被识别出来，避免拿坏仓库当正常仓库继续写。
/// </summary>
public class VaultGitTests
{
    private static string NewRepoDirectory()
        => Path.Combine(Path.GetTempPath(), "nopenote-git-" + Guid.NewGuid().ToString("N"));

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
    public async Task InitializingCreatesAVerifiableHistoryAndCommitsLand()
    {
        if (!await VaultGit.IsAvailableAsync())
        {
            return;
        }

        string root = NewRepoDirectory();
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "note.md"), "first");

            Assert.True(await VaultGit.InitializeAsync(root));
            Assert.True(await VaultGit.VerifyAsync(root));

            File.WriteAllText(Path.Combine(root, "note.md"), "second");
            Assert.True(await VaultGit.CommitAsync(root, "note: update 11111111-1111-4111-8111-111111111111"));
            Assert.True(await VaultGit.VerifyAsync(root));

            string log = File.ReadAllText(Path.Combine(root, ".git", "logs", "HEAD"));
            Assert.Contains("note: update 11111111-1111-4111-8111-111111111111", log);
            Assert.Contains("chore: initialize vault", log);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task ABrokenRepositoryFailsVerification()
    {
        if (!await VaultGit.IsAvailableAsync())
        {
            return;
        }

        string root = NewRepoDirectory();
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "note.md"), "first");
            Assert.True(await VaultGit.InitializeAsync(root));

            File.WriteAllText(Path.Combine(root, ".git", "HEAD"), "this is not a ref");

            Assert.False(await VaultGit.VerifyAsync(root));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task CommittingOutsideARepositoryFails()
    {
        if (!await VaultGit.IsAvailableAsync())
        {
            return;
        }

        string root = NewRepoDirectory();
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "note.md"), "content");

            Assert.False(await VaultGit.CommitAsync(root, "note: create whatever"));
            Assert.False(await VaultGit.VerifyAsync(root));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task TheCommitterWrapsTheExecutable()
    {
        if (!await VaultGit.IsAvailableAsync())
        {
            return;
        }

        string root = NewRepoDirectory();
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "note.md"), "first");
            Assert.True(await VaultGit.InitializeAsync(root));

            var committer = new ProcessGitCommitter(root);
            File.AppendAllText(Path.Combine(root, "note.md"), "\nmore");

            Assert.True(await committer.CommitAsync("note: update 22222222-2222-4222-8222-222222222222"));
        }
        finally
        {
            Cleanup(root);
        }
    }
}
