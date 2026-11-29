using System;
using System.Collections.Generic;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteQueryParserTests
{
    [Fact]
    public void PrefixesAreRecognisedAndStripped()
    {
        IReadOnlyList<NoteQueryToken> tokens =
            NoteQueryParser.Parse("tag:work folder:notes title:hello plain");

        Assert.Equal(4, tokens.Count);
        Assert.Equal(NoteQueryTokenKind.Tag, tokens[0].Kind);
        Assert.Equal("work", tokens[0].Term);
        Assert.Equal(NoteQueryTokenKind.Folder, tokens[1].Kind);
        Assert.Equal("notes", tokens[1].Term);
        Assert.Equal(NoteQueryTokenKind.Title, tokens[2].Kind);
        Assert.Equal("hello", tokens[2].Term);
        Assert.Equal(NoteQueryTokenKind.Text, tokens[3].Kind);
        Assert.Equal("plain", tokens[3].Term);
    }

    [Fact]
    public void PrefixesAreCaseInsensitive()
    {
        IReadOnlyList<NoteQueryToken> tokens =
            NoteQueryParser.Parse("TAG:Work FOlDER:Notes TiTLE:Plan");

        Assert.Equal(NoteQueryTokenKind.Tag, tokens[0].Kind);
        Assert.Equal("Work", tokens[0].Term);
        Assert.Equal(NoteQueryTokenKind.Folder, tokens[1].Kind);
        Assert.Equal("Notes", tokens[1].Term);
        Assert.Equal(NoteQueryTokenKind.Title, tokens[2].Kind);
        Assert.Equal("Plan", tokens[2].Term);
    }

    [Fact]
    public void UnknownColonWordStaysPlainText()
    {
        NoteQueryToken token = Assert.Single(NoteQueryParser.Parse("notag:value").ToArray());

        Assert.Equal(NoteQueryTokenKind.Text, token.Kind);
        Assert.Equal("notag:value", token.Term);
    }

    [Fact]
    public void ExtraSpacesAreCollapsed()
    {
        IReadOnlyList<NoteQueryToken> tokens = NoteQueryParser.Parse("  alpha   beta  ");

        Assert.Equal(2, tokens.Count);
        Assert.Equal("alpha", tokens[0].Term);
        Assert.Equal("beta", tokens[1].Term);
    }

    [Fact]
    public void EmptyTextHasNoTokens()
    {
        Assert.Empty(NoteQueryParser.Parse(string.Empty));
        Assert.Empty(NoteQueryParser.Parse("   "));
        Assert.Empty(NoteQueryParser.Parse(null));
    }

    [Fact]
    public void EmptyTermIsKeptForTheMatcherToDecide()
    {
        NoteQueryToken token = Assert.Single(NoteQueryParser.Parse("title:").ToArray());

        Assert.Equal(NoteQueryTokenKind.Title, token.Kind);
        Assert.Equal(string.Empty, token.Term);
    }
}
