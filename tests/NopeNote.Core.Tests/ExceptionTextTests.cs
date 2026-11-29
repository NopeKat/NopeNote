using System;
using System.IO;
using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class ExceptionTextTests
{
    [Fact]
    public void UsesTheMessageWhenThereIsOne()
    {
        Assert.Equal("disk is full", ExceptionText.Describe(new IOException("disk is full")));
    }

    [Fact]
    public void FallsBackToTheTypeNameWhenTheMessageIsEmpty()
    {
        // 默认消息非空的异常（如 InvalidOperationException）不会走到回落分支，
        // 这里用显式空消息来验证。
        Assert.Equal(nameof(EmptyMessageException), ExceptionText.Describe(new EmptyMessageException()));
    }

    [Fact]
    public void FallsBackWhenTheMessageIsBlank()
    {
        Assert.Equal(nameof(IOException), ExceptionText.Describe(new IOException("   ")));
    }

    [Fact]
    public void RejectsANullException()
    {
        Assert.Throws<ArgumentNullException>(() => ExceptionText.Describe(null!));
    }

    private sealed class EmptyMessageException : IOException
    {
        public override string Message => string.Empty;
    }
}
