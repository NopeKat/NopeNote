using NopeNote.Core.Vault;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 提交队列决定用户看到的 git 历史长什么样：结构变更各占一个提交，
/// 频繁编辑压成一个。顺序错乱或把编辑吞掉，历史就不可读了。
/// </summary>
public class GitCommitQueueTests
{
    private sealed class RecordingCommitter : IVaultGitCommitter
    {
        private readonly ConcurrentQueue<string> _messages = new();

        public IReadOnlyList<string> Messages => _messages.ToArray();

        public HashSet<string> FailOn { get; } = new(StringComparer.Ordinal);

        public Task<bool> CommitAsync(string message, CancellationToken cancellationToken = default)
        {
            _messages.Enqueue(message);
            if (FailOn.Contains(message))
            {
                throw new InvalidOperationException($"commit failed: {message}");
            }

            return Task.FromResult(true);
        }
    }

    private static GitCommitQueue NewQueue(
        IVaultGitCommitter committer,
        TimeSpan debounce,
        Action<Exception>? onCommitFailed = null)
        => new(committer, debounce, onCommitFailed);

    [Fact]
    public async Task StructuralMessagesKeepTheirOwnCommits()
    {
        var committer = new RecordingCommitter();
        GitCommitQueue queue = NewQueue(committer, TimeSpan.FromMilliseconds(20));

        queue.Enqueue("notes: add a");
        queue.Enqueue("notes: add a");

        await queue.FlushAsync();

        Assert.Equal(new[] { "notes: add a", "notes: add a" }, committer.Messages);
    }

    [Fact]
    public async Task UpdatesInsideTheWindowCollapseToTheLastOne()
    {
        var committer = new RecordingCommitter();
        GitCommitQueue queue = NewQueue(committer, TimeSpan.FromMilliseconds(80));

        queue.ScheduleUpdate("notes: edit first");
        queue.ScheduleUpdate("notes: edit second");
        queue.ScheduleUpdate("notes: edit third");

        await queue.FlushAsync();

        Assert.Equal(new[] { "notes: edit third" }, committer.Messages);
    }

    [Fact]
    public async Task AStructuralCommitShipsThePendingUpdateFirst()
    {
        var committer = new RecordingCommitter();
        GitCommitQueue queue = NewQueue(committer, TimeSpan.FromMinutes(5));

        queue.ScheduleUpdate("notes: edit");
        queue.Enqueue("notes: delete");

        await queue.FlushAsync();

        Assert.Equal(new[] { "notes: edit", "notes: delete" }, committer.Messages);
    }

    [Fact]
    public async Task AZeroWindowCommitsTheUpdateRightAway()
    {
        var committer = new RecordingCommitter();
        GitCommitQueue queue = NewQueue(committer, TimeSpan.Zero);

        queue.ScheduleUpdate("notes: edit");

        await queue.FlushAsync();

        Assert.Equal(new[] { "notes: edit" }, committer.Messages);
    }

    [Fact]
    public async Task AFailedCommitIsReportedAndTheQueueKeepsGoing()
    {
        var committer = new RecordingCommitter();
        committer.FailOn.Add("notes: broken");
        var failures = new ConcurrentQueue<Exception>();
        GitCommitQueue queue = NewQueue(committer, TimeSpan.FromMilliseconds(20), failures.Enqueue);

        queue.Enqueue("notes: broken");
        queue.Enqueue("notes: fine");

        await queue.FlushAsync();

        Assert.Equal(new[] { "notes: broken", "notes: fine" }, committer.Messages);
        Assert.Single(failures);
        Assert.Contains("broken", failures.First().Message);
    }

    [Fact]
    public async Task PendingStateClearsOnlyAfterTheLastCommit()
    {
        var committer = new RecordingCommitter();
        GitCommitQueue queue = NewQueue(committer, TimeSpan.FromMinutes(5));

        Assert.False(queue.HasPendingCommits);

        queue.ScheduleUpdate("notes: edit");
        Assert.True(queue.HasPendingCommits);

        queue.Enqueue("notes: delete");
        Assert.True(queue.HasPendingCommits);

        await queue.FlushAsync();

        Assert.False(queue.HasPendingCommits);
        Assert.Equal(2, committer.Messages.Count);
    }

    [Fact]
    public async Task FlushingAnIdleQueueReturnsImmediately()
    {
        var committer = new RecordingCommitter();
        GitCommitQueue queue = NewQueue(committer, TimeSpan.FromMinutes(5));

        await queue.FlushAsync().WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Empty(committer.Messages);
    }

    [Fact]
    public async Task EveryQueuedMessageIsDeliveredOnce()
    {
        var committer = new RecordingCommitter();
        GitCommitQueue queue = NewQueue(committer, TimeSpan.FromMilliseconds(10));

        for (int i = 0; i < 25; i++)
        {
            queue.Enqueue($"notes: add {i}");
        }

        await queue.FlushAsync();

        Assert.Equal(25, committer.Messages.Count);
        Assert.Equal(
            Enumerable.Range(0, 25).Select(i => $"notes: add {i}"),
            committer.Messages);
    }
}
