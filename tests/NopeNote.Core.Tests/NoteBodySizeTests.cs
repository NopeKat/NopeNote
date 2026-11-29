using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class NoteBodySizeTests
{
    [Fact]
    public void EmptyOrShortTextIsNeverOverTheThreshold()
    {
        Assert.False(NoteBodySize.IsOverNoticeThreshold(null));
        Assert.False(NoteBodySize.IsOverNoticeThreshold(string.Empty));
        Assert.False(NoteBodySize.IsOverNoticeThreshold(new string('a', 1000)));
    }

    [Fact]
    public void ExactlyTheThresholdStaysUnderNotice()
    {
        string text = new('a', NoteBodySize.NoticeThreshold);

        Assert.False(NoteBodySize.IsOverNoticeThreshold(text));
    }

    [Fact]
    public void OneAsciiCharPastTheThresholdIsReported()
    {
        string text = new('a', NoteBodySize.NoticeThreshold + 1);

        Assert.True(NoteBodySize.IsOverNoticeThreshold(text));
    }

    [Fact]
    public void MultiByteTextPastTheThresholdIsReported()
    {
        // 每字三字节，七十万字约 2.1 MB，长度也超过提前退出的门槛。
        string text = new('中', 700_000);

        Assert.True(NoteBodySize.IsOverNoticeThreshold(text));
    }
}
