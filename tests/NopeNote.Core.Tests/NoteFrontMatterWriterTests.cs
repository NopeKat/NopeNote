using NopeNote.Core.Notes;
using System;
using System.Collections.Generic;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 写回时字段顺序、引号规则和未知键的保留方式都会直接落到用户文件上，
/// 所以这里逐条钉住，改格式必须同时改测试。
/// </summary>
public class NoteFrontMatterWriterTests
{
    private static readonly Guid Id = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly DateTimeOffset Created = new(2026, 11, 21, 9, 0, 0, TimeSpan.Zero);

    private static string Build(
        string? title = "Sample",
        IReadOnlyList<string>? tags = null,
        bool pinned = false,
        string body = "Body text.",
        IReadOnlyList<string>? preserved = null,
        DateTimeOffset? deletedAt = null,
        string? folder = null)
        => NoteFrontMatterWriter.Build(
            Id,
            Created,
            Created.AddMinutes(10),
            title,
            tags ?? Array.Empty<string>(),
            pinned,
            body,
            preserved,
            deletedAt,
            folder);

    [Fact]
    public void KeysComeOutInTheFixedOrder()
    {
        string text = Build(tags: new[] { "work" }, pinned: true, folder: "Plans");

        Assert.Equal(
            "---\n" +
            "id: 11111111-1111-4111-8111-111111111111\n" +
            "created: 2026-11-21T09:00:00Z\n" +
            "updated: 2026-11-21T09:10:00Z\n" +
            "title: Sample\n" +
            "tags: [work]\n" +
            "folder: Plans\n" +
            "pinned: true\n" +
            "---\n" +
            "\n" +
            "Body text.",
            text);
    }

    [Fact]
    public void OptionalKeysAreOmittedWhenEmpty()
    {
        string text = Build(title: null, tags: Array.Empty<string>(), folder: "  ");

        Assert.DoesNotContain("title:", text);
        Assert.DoesNotContain("tags:", text);
        Assert.DoesNotContain("folder:", text);
        Assert.Contains("pinned: false\n", text);
    }

    [Fact]
    public void DeletedAtSitsAfterPinned()
    {
        string text = Build(deletedAt: Created.AddDays(1));

        Assert.Contains("pinned: false\ndeletedAt: 2026-11-22T09:00:00Z\n---\n", text);
    }

    [Fact]
    public void TimestampsAreWrittenInUtc()
    {
        DateTimeOffset local = new(2026, 11, 21, 17, 0, 0, TimeSpan.FromHours(8));

        Assert.Equal("2026-11-21T09:00:00Z", NoteFrontMatterWriter.FormatTimestamp(local));
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("with: colon", "\"with: colon\"")]
    [InlineData("hash # here", "\"hash # here\"")]
    [InlineData("- leading dash", "\"- leading dash\"")]
    [InlineData("  leading space", "leading space")]
    [InlineData("a, b", "\"a, b\"")]
    [InlineData("[bracket]", "\"[bracket]\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData("back\\slash", "back\\slash")]
    public void ScalarsAreQuotedOnlyWhenTheyNeedIt(string value, string expected)
    {
        string text = Build(title: value);

        Assert.Contains($"title: {expected}\n", text);
    }

    [Fact]
    public void TagsGoThroughTheSameQuotingRule()
    {
        string text = Build(tags: new[] { "plain", "a, b", "  spaced" });

        Assert.Contains("tags: [plain, \"a, b\", \"  spaced\"]\n", text);
    }

    [Fact]
    public void UnknownFrontMatterKeysAreKeptAtTheEnd()
    {
        string text = Build(preserved: new[]
        {
            "id: 0",
            "title: old",
            "pinned: false",
            "custom: keep me",
            "another: 1",
        });

        Assert.Contains("custom: keep me\nanother: 1\n---\n", text);
        Assert.DoesNotContain("title: old", text);
        Assert.Single(SplitLines(text), line => line.StartsWith("title:", StringComparison.Ordinal));
    }

    [Fact]
    public void BlankPreservedLinesAreSkipped()
    {
        string text = Build(preserved: new[] { "", "   ", "custom: keep" });

        Assert.Contains("pinned: false\ncustom: keep\n---\n", text);
    }

    [Fact]
    public void BodyLineEndingsAreNormalised()
    {
        string text = Build(body: "one\r\ntwo\rthree");

        Assert.EndsWith("---\n\none\ntwo\nthree", text);
        Assert.DoesNotContain('\r', text);
    }

    [Fact]
    public void TitleForWriteOnlyKeepsATitleThatWasAlreadyThere()
    {
        Assert.Equal("explicit", NoteFrontMatterWriter.TitleForWrite(null, "old", "explicit"));
        Assert.Equal("old", NoteFrontMatterWriter.TitleForWrite(new[] { "title: old" }, "old", null));
        Assert.Null(NoteFrontMatterWriter.TitleForWrite(new[] { "id: 1" }, "derived", null));
        Assert.Null(NoteFrontMatterWriter.TitleForWrite(null, "derived", null));
    }

    [Fact]
    public void HasFrontMatterKeyIgnoresTheValueAndSurroundingSpace()
    {
        string[] lines = { "  title :  spaced", "no colon here", ":empty" };

        Assert.True(NoteFrontMatterWriter.HasFrontMatterKey(lines, "title"));
        Assert.False(NoteFrontMatterWriter.HasFrontMatterKey(lines, "tags"));
        Assert.False(NoteFrontMatterWriter.HasFrontMatterKey(lines, ""));
    }

    private static string[] SplitLines(string text) => text.Split('\n');
}
