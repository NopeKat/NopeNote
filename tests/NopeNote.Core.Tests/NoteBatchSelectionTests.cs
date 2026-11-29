using System.Collections.Generic;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class NoteBatchSelectionTests
{
    private static readonly INoteDisplayText Display = new FakeDisplayText();

    private static List<Note> Notes(params bool[] selected)
    {
        var notes = new List<Note>();
        foreach (bool value in selected)
        {
            notes.Add(new Note(Display) { IsSelected = value });
        }

        return notes;
    }

    [Fact]
    public void CountsOnlyTheSelectedNotes()
    {
        Assert.Equal(2, NoteBatchSelection.Count(Notes(true, false, true)));
        Assert.Equal(0, NoteBatchSelection.Count(Notes(false, false)));
    }

    [Fact]
    public void TreatsAnEmptyListAsNotAllSelected()
    {
        Assert.False(NoteBatchSelection.AreAllSelected(Notes()));
        Assert.False(NoteBatchSelection.AreAllSelected(Notes(false)));
        Assert.True(NoteBatchSelection.AreAllSelected(Notes(true, true)));
    }

    [Fact]
    public void ToggleAllSelectsEverythingWhenPartiallySelected()
    {
        List<Note> notes = Notes(true, false, false);

        NoteBatchSelection.ToggleAll(notes);

        Assert.True(NoteBatchSelection.AreAllSelected(notes));
        Assert.Equal(3, NoteBatchSelection.Count(notes));
    }

    [Fact]
    public void ToggleAllClearsEverythingWhenAllSelected()
    {
        List<Note> notes = Notes(true, true);

        NoteBatchSelection.ToggleAll(notes);

        Assert.Equal(0, NoteBatchSelection.Count(notes));
        Assert.False(NoteBatchSelection.AreAllSelected(notes));
    }

    [Fact]
    public void ToggleAllOnAnEmptyListChangesNothing()
    {
        List<Note> notes = Notes();

        NoteBatchSelection.ToggleAll(notes);

        Assert.Empty(notes);
    }

    private sealed class FakeDisplayText : INoteDisplayText
    {
        public string Untitled => "Untitled";

        public string Broken => "Broken";

        public string Unreadable => "Unreadable";

        public string SelectionCheckName => "Select";
    }
}
