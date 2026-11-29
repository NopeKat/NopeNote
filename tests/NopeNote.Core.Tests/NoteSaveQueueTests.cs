using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteSaveQueueTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    [Fact]
    public async Task SaveRunsOnceAndReportsInOrder()
    {
        FakeSaver saver = new();
        RecordingObserver observer = new();
        RecordingLog log = new();
        NoteSaveQueue queue = new(observer, saver, log);

        Note note = new Note(Display);
        note.Text = "body";

        await queue.SaveAsync(note);

        Assert.Equal(new[] { "save-started", "saved-dirty", "save-finished" }, observer.Events);
        Assert.Same(note, Assert.Single(saver.Saved));
        Assert.False(queue.IsSaving);
        Assert.Empty(log.Errors);
    }

    [Fact]
    public async Task RequestsDuringSaveAreMergedIntoTheSameQueue()
    {
        FakeSaver saver = new();
        RecordingObserver observer = new();
        NoteSaveQueue queue = new(observer, saver, new RecordingLog());

        TaskCompletionSource<bool> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        saver.BeforeSave = _ => gate.Task;

        Note first = new Note(Display);
        Note second = new Note(Display);

        Task firstSave = queue.SaveAsync(first);
        await WaitUntil(() => saver.Saved.Count == 1);
        Assert.True(queue.IsSaving);

        Task secondSave = queue.SaveAsync(second);
        gate.SetResult(true);

        await firstSave;
        await secondSave;

        Assert.Equal(2, saver.Saved.Count);
        Assert.Same(second, saver.Saved[1]);
        Assert.False(queue.IsSaving);
    }

    [Fact]
    public async Task CancellingThePendingNoteSkipsItsSave()
    {
        FakeSaver saver = new();
        NoteSaveQueue queue = new(new RecordingObserver(), saver, new RecordingLog());

        TaskCompletionSource<bool> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        saver.BeforeSave = _ => gate.Task;

        Note deleted = new Note(Display);
        Note queued = new Note(Display);

        Task firstSave = queue.SaveAsync(deleted);
        await WaitUntil(() => saver.Saved.Count == 1);

        Task pendingSave = queue.SaveAsync(queued);
        queue.CancelPending(queued);
        gate.SetResult(true);

        await firstSave;
        await pendingSave;

        Assert.Same(deleted, Assert.Single(saver.Saved));
    }

    [Fact]
    public async Task ConflictRebasesAndReports()
    {
        FakeSaver saver = new()
        {
            ConflictOnSave = new VaultConflictException("conflicts/note.md"),
        };
        RecordingObserver observer = new();
        NoteSaveQueue queue = new(observer, saver, new RecordingLog());

        Task saved = queue.SaveAsync(new Note(Display));
        await saved;

        Assert.Single(saver.Rebased);
        Assert.Equal(
            new[] { "save-started", "not-saved", "conflict", "save-finished" },
            observer.Events);
        Assert.Empty(observer.Failures);
    }

    [Fact]
    public async Task FailedRebaseIsOnlyLogged()
    {
        FakeSaver saver = new()
        {
            ConflictOnSave = new VaultConflictException("conflicts/note.md"),
            FailureOnRebase = new InvalidOperationException("disk gone"),
        };
        RecordingObserver observer = new();
        RecordingLog log = new();
        NoteSaveQueue queue = new(observer, saver, log);

        await queue.SaveAsync(new Note(Display));

        Assert.Contains(log.Warnings, line => line.Contains("conflict rebase failed", StringComparison.Ordinal));
        Assert.Contains("conflict", observer.Events);
        Assert.Empty(observer.Failures);
    }

    [Fact]
    public async Task PlainFailureIsLoggedAndReported()
    {
        VaultTimeoutException timeout = new(TimeSpan.FromSeconds(5), mayHaveCompleted: true);
        FakeSaver saver = new() { FailureOnSave = timeout };
        RecordingObserver observer = new();
        RecordingLog log = new();
        NoteSaveQueue queue = new(observer, saver, log);

        await queue.SaveAsync(new Note(Display));

        Assert.Equal(
            new[] { "save-started", "not-saved", "failed", "save-finished" },
            observer.Events);
        Assert.Same(timeout, Assert.Single(observer.Failures));
        Assert.Contains(log.Errors, line => line.Contains("save note failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WaitIdleReturnsOnlyAfterTheQueueDrains()
    {
        FakeSaver saver = new();
        NoteSaveQueue queue = new(new RecordingObserver(), saver, new RecordingLog());

        TaskCompletionSource<bool> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        saver.BeforeSave = _ => gate.Task;

        Task save = queue.SaveAsync(new Note(Display));
        await WaitUntil(() => saver.Saved.Count == 1);

        Task idle = queue.WaitIdleAsync();
        Assert.False(idle.IsCompleted);

        gate.SetResult(true);
        await save;
        await idle;

        Assert.True(idle.IsCompleted);
        Assert.False(queue.IsSaving);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 200; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(5);
        }

        Assert.True(condition(), "the expected state was not reached in time.");
    }

    private sealed class FakeSaver : INoteSaver
    {
        public readonly List<Note> Saved = new();

        public readonly List<Note> Rebased = new();

        public Func<Note, Task>? BeforeSave { get; set; }

        public Exception? ConflictOnSave { get; set; }

        public Exception? FailureOnSave { get; set; }

        public Exception? FailureOnRebase { get; set; }

        public async Task SaveAsync(Note note)
        {
            Saved.Add(note);

            if (BeforeSave is not null)
            {
                await BeforeSave(note);
            }

            if (ConflictOnSave is not null)
            {
                throw ConflictOnSave;
            }

            if (FailureOnSave is not null)
            {
                throw FailureOnSave;
            }
        }

        public Task RefreshBaseAsync(Note note)
        {
            Rebased.Add(note);

            if (FailureOnRebase is not null)
            {
                throw FailureOnRebase;
            }

            return Task.CompletedTask;
        }
    }

    private sealed class RecordingObserver : INoteSaveObserver
    {
        public readonly List<string> Events = new();

        public readonly List<Exception> Failures = new();

        public void SaveStarted() => Events.Add("save-started");

        public void SaveFinished() => Events.Add("save-finished");

        public void NoteSaved(Note note, bool hadUnsavedChanges)
            => Events.Add(hadUnsavedChanges ? "saved-dirty" : "saved");

        public void NoteNotSaved(Note note) => Events.Add("not-saved");

        public void NoteConflict(Note note, VaultConflictException conflict) => Events.Add("conflict");

        public void NoteSaveFailed(Note note, Exception exception)
        {
            Events.Add("failed");
            Failures.Add(exception);
        }
    }

    private sealed class RecordingLog : INoteSaveLog
    {
        public readonly List<string> Warnings = new();

        public readonly List<string> Errors = new();

        public void Warn(string message) => Warnings.Add(message);

        public void Error(string message, Exception exception) => Errors.Add(message);
    }

    private sealed class FakeDisplayText : INoteDisplayText
    {
        public string Untitled => "Untitled";

        public string Broken => "Broken";

        public string Unreadable => "Unreadable";

        public string SelectionCheckName => "Select note";
    }
}
