using System;

namespace NopeNote.Core.Notes;

/// <summary>队列的日志出口；具体落到文件还是别处由宿主决定。</summary>
public interface INoteSaveLog
{
    void Warn(string message);

    void Error(string message, Exception exception);
}
