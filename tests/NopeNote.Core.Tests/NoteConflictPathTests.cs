using NopeNote.Core.Notes;
using System;
using System.IO;
using Xunit;

namespace NopeNote.Core.Tests;

public class NoteConflictPathTests
{
    [Fact]
    public void FallsBackToTheVaultRootForABlankPath()
    {
        string root = Path.Combine(Path.GetTempPath(), "vault");

        Assert.Equal(root, NoteConflictPath.Resolve(null, root));
        Assert.Equal(root, NoteConflictPath.Resolve("   ", root));
        Assert.Equal(root, NoteConflictPath.Resolve(string.Empty, root));
    }

    [Fact]
    public void CombinesARelativePathUnderTheRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), "vault");
        string expected = Path.GetFullPath(Path.Combine(root, "conflict", "note.md"));

        Assert.Equal(expected, NoteConflictPath.Resolve(Path.Combine("conflict", "note.md"), root));
    }

    [Fact]
    public void KeepsAnAbsolutePathUntouched()
    {
        string absolute = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "elsewhere", "note.md"));

        Assert.Equal(absolute, NoteConflictPath.Resolve(absolute, Path.Combine(Path.GetTempPath(), "vault")));
    }

    [Fact]
    public void RejectsANullRoot()
    {
        Assert.Throws<ArgumentNullException>(() => NoteConflictPath.Resolve("note.md", null!));
    }
}
