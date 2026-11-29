namespace NopeNote.Core.Notes;

/// <summary>
/// 匹配时需要的一小份只读投影：标题、正文、标签、文件夹与更新时间。
/// 由宿主从自己的笔记模型里投影出来，Core 因此不必知道任何界面类型。
/// </summary>
public readonly record struct NoteMatchTarget(
    string Title,
    string Body,
    IReadOnlyList<string> Tags,
    string Folder,
    DateTimeOffset Updated);
