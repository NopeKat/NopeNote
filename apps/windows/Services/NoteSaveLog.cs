using System;
using NopeNote.Core.Notes;
using NopeNote.Windows.Helpers;

namespace NopeNote.Windows.Services;

/// <summary>把保存队列的日志接到应用日志文件。</summary>
public sealed class NoteSaveLog : INoteSaveLog
{
    public static readonly NoteSaveLog Instance = new();

    public void Warn(string message)
        => FileLog.Warn(message);

    public void Error(string message, Exception exception)
        => FileLog.Error(message, exception);
}
