using System;
using System.Collections.Generic;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public sealed class NoteMatcherTests
{
    private static readonly string[] NoTags = Array.Empty<string>();

    [Fact]
    public void EmptyQueryMatchesEveryNote()
    {
        NoteQuery query = new();

        Assert.True(NoteMatcher.Matches(query, Target("Daily")));
        Assert.True(NoteMatcher.MatchesSummary(query, Target("Daily")));
    }

    [Fact]
    public void PlainQueryHitOnBodyTitleOrTag()
    {
        NoteQuery query = new() { Text = "plan" };

        Assert.True(NoteMatcher.Matches(query, Target("Daily", "plan the week")));
        Assert.True(NoteMatcher.Matches(query, Target("The plan", "nothing")));
        Assert.True(NoteMatcher.Matches(query, Target("Daily", "nothing", new[] { "Plan" })));
        Assert.False(NoteMatcher.Matches(query, Target("Daily", "nothing")));
    }

    [Fact]
    public void PlainQueryIsCaseInsensitive()
    {
        NoteQuery query = new() { Text = "PLAN" };

        Assert.True(NoteMatcher.Matches(query, Target("Daily", "plan the week")));
    }

    [Fact]
    public void SyntaxRequiresEveryTokenToHit()
    {
        NoteQuery both = new() { Text = "alpha beta", UseSyntax = true };
        NoteQuery missing = new() { Text = "alpha gamma", UseSyntax = true };
        NoteMatchTarget target = Target("Daily", "alpha beta");

        Assert.True(NoteMatcher.Matches(both, target));
        Assert.False(NoteMatcher.Matches(missing, target));
    }

    [Fact]
    public void TagPrefixMatchesTagNamesIgnoringCase()
    {
        NoteQuery hit = new() { Text = "tag:work", UseSyntax = true };
        NoteQuery miss = new() { Text = "tag:home", UseSyntax = true };
        NoteMatchTarget target = Target("Daily", "", new[] { "Work" });

        Assert.True(NoteMatcher.Matches(hit, target));
        Assert.False(NoteMatcher.Matches(miss, target));
    }

    [Fact]
    public void FolderPrefixIncludesSubfoldersOnly()
    {
        NoteQuery query = new() { Text = "folder:work", UseSyntax = true };

        Assert.True(NoteMatcher.Matches(query, Target("Daily", "", null, "Work/2026")));
        Assert.True(NoteMatcher.Matches(query, Target("Daily", "", null, "work")));
        Assert.False(NoteMatcher.Matches(query, Target("Daily", "", null, "Workshop")));
    }

    [Fact]
    public void TitlePrefixStillFallsBackToBodyUnlessTitleOnly()
    {
        NoteQuery query = new() { Text = "title:plan", UseSyntax = true };
        NoteQuery titleOnly = new() { Text = "title:plan", UseSyntax = true, TitleOnly = true };
        NoteMatchTarget target = Target("Daily", "plan the week");

        Assert.True(NoteMatcher.Matches(query, target));
        Assert.False(NoteMatcher.Matches(titleOnly, target));
    }

    [Fact]
    public void TitleOnlyNeverLooksAtBody()
    {
        NoteQuery query = new() { Text = "plan", UseSyntax = true, TitleOnly = true };

        Assert.False(NoteMatcher.Matches(query, Target("Daily", "plan the week")));
        Assert.True(NoteMatcher.Matches(query, Target("Weekly plan", "")));
    }

    [Fact]
    public void TagFilterIsCaseInsensitive()
    {
        NoteQuery query = new() { Tag = "work" };

        Assert.True(NoteMatcher.Matches(query, Target("Daily", "", new[] { "Work" })));
        Assert.False(NoteMatcher.Matches(query, Target("Daily", "", new[] { "Home" })));
    }

    [Fact]
    public void FolderFilterIncludesSubfolders()
    {
        NoteQuery query = new() { Folder = "Work" };

        Assert.True(NoteMatcher.Matches(query, Target("Daily", "", null, "Work/Ideas")));
        Assert.False(NoteMatcher.Matches(query, Target("Daily", "", null, "Personal")));
    }

    [Fact]
    public void DaysFilterExcludesOlderNotes()
    {
        NoteQuery sevenDays = new() { Days = 7 };

        Assert.False(NoteMatcher.Matches(sevenDays, Target("Old", "", null, "", DateTimeOffset.Now.AddDays(-10))));
        Assert.True(NoteMatcher.Matches(sevenDays, Target("Recent", "", null, "", DateTimeOffset.Now.AddDays(-3))));
    }

    [Fact]
    public void SummaryKeepsBodyCandidatesInNonTitleMode()
    {
        NoteQuery query = new() { Text = "alpha", UseSyntax = true };
        NoteMatchTarget target = Target("Beta", string.Empty);

        Assert.True(NoteMatcher.MatchesSummary(query, target));
        Assert.False(NoteMatcher.Matches(query, target));
    }

    [Fact]
    public void SummaryRejectsTokensItCanDecideOn()
    {
        NoteQuery wrongTag = new() { Text = "tag:home", UseSyntax = true };
        NoteQuery wrongTitle = new() { Text = "plan", UseSyntax = true, TitleOnly = true };

        Assert.False(NoteMatcher.MatchesSummary(wrongTag, Target("Daily", "", new[] { "Work" })));
        Assert.False(NoteMatcher.MatchesSummary(wrongTitle, Target("Daily")));
        Assert.True(NoteMatcher.MatchesSummary(wrongTitle, Target("Weekly plan")));
    }

    [Fact]
    public void SummaryWithoutSyntaxOnlyAppliesDropdownFilters()
    {
        NoteQuery query = new() { Text = "anything", UseSyntax = false, Tag = "work" };

        Assert.True(NoteMatcher.MatchesSummary(query, Target("Daily", "", new[] { "Work" })));
        Assert.False(NoteMatcher.MatchesSummary(query, Target("Daily", "", new[] { "Home" })));
    }

    [Fact]
    public void EmptyTagTermRejectsEveryNote()
    {
        NoteQuery query = new() { Text = "tag:", UseSyntax = true };
        NoteMatchTarget target = Target("Daily", "", new[] { "Work" });

        Assert.False(NoteMatcher.Matches(query, target));
        Assert.False(NoteMatcher.MatchesSummary(query, target));
    }

    [Fact]
    public void EmptyFolderTermPassesAndEmptyTitleTermIsSkipped()
    {
        NoteQuery emptyFolder = new() { Text = "folder:", UseSyntax = true };
        NoteQuery emptyTitle = new() { Text = "title:", UseSyntax = true, TitleOnly = true };

        Assert.True(NoteMatcher.Matches(emptyFolder, Target("Daily")));
        Assert.True(NoteMatcher.Matches(emptyTitle, Target("Daily")));
    }

    private static NoteMatchTarget Target(
        string title,
        string body = "",
        string[]? tags = null,
        string folder = "",
        DateTimeOffset? updated = null)
        => new(title, body, tags ?? NoTags, folder, updated ?? DateTimeOffset.Now);
}
