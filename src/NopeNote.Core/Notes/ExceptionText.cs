using System;

namespace NopeNote.Core.Notes;

/// <summary>
/// 给用户看的失败描述：有消息就用消息，空消息回落到异常类型名。
/// 三个页面与独立笔记窗口过去各写一份，口径必须一致。
/// </summary>
public static class ExceptionText
{
    public static string Describe(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return string.IsNullOrWhiteSpace(exception.Message)
            ? exception.GetType().Name
            : exception.Message;
    }
}
