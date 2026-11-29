using System.Collections.Generic;
using System.IO;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class NoteTextHelpersTests
{
    [Theory]
    [InlineData("a\\b//c/", "a/b/c")]
    [InlineData("/x/", "x")]
    [InlineData("  a/b  ", "a/b")]
    [InlineData("a//b///c", "a/b/c")]
    public void NormalizeFolder_unifies_separators_and_slashes(string input, string expected)
    {
        Assert.Equal(expected, NoteFolders.Normalize(input));
    }

    [Fact]
    public void NormalizeFolder_treats_null_and_blank_as_root()
    {
        Assert.Equal(string.Empty, NoteFolders.Normalize(null));
        Assert.Equal(string.Empty, NoteFolders.Normalize("  /  "));
    }

    [Fact]
    public void ParseTags_splits_on_all_separators_and_dedupes()
    {
        List<string> tags = NoteTags.Parse("a, b, A，c、b");

        Assert.Equal(new[] { "a", "b", "c" }, tags);
    }

    [Fact]
    public void ParseTags_ignores_blank_input_and_whitespace_parts()
    {
        Assert.Empty(NoteTags.Parse(string.Empty));
        Assert.Empty(NoteTags.Parse(" , ，、 "));
        Assert.Equal(new[] { "x" }, NoteTags.Parse(" , x , "));
    }

    [Fact]
    public void Merge_keeps_existing_order_and_skips_duplicates()
    {
        List<string> merged = NoteTags.Merge(new[] { "a", "B" }, new[] { "b", "c" });

        Assert.Equal(new[] { "a", "B", "c" }, merged);
    }

    [Fact]
    public void Equal_compares_count_and_each_tag_case_insensitively()
    {
        Assert.True(NoteTags.Equal(new[] { "a", "B" }, new[] { "A", "b" }));
        Assert.False(NoteTags.Equal(new[] { "a", "b" }, new[] { "b", "a" }));
        Assert.False(NoteTags.Equal(new[] { "a" }, new[] { "a", "b" }));
    }

    [Fact]
    public void Sanitize_replaces_invalid_characters_and_trims()
    {
        string sanitized = NoteFileNames.Sanitize("  a/b:c*?  ");

        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            Assert.DoesNotContain(invalid, sanitized);
        }

        Assert.Equal(sanitized.Trim(), sanitized);
        Assert.StartsWith("a-", sanitized);
    }

    [Fact]
    public void BuildDocument_escapes_title_and_body()
    {
        string html = NoteHtmlExport.BuildDocument("A<B>&\"", "<x> & y");

        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("A&lt;B&gt;&amp;", html);
        Assert.Contains("&lt;x&gt; &amp; y", html);
        Assert.DoesNotContain("<x>", html);
    }
}
