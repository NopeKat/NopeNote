using NopeNote.Core.Notes;

namespace NopeNote.Windows.Helpers;

/// <summary>把资源串接给 Core 的笔记模型，避免模型直接依赖 ResourceLoader。</summary>
internal sealed class NoteDisplayText : INoteDisplayText
{
    internal static readonly NoteDisplayText Instance = new();

    public string Untitled => Strings.Get(StringKeys.NotesUntitled);

    public string Broken => Strings.Get(StringKeys.NotesBrokenNote);

    public string Unreadable => Strings.Get(StringKeys.NotesUnreadableNote);

    public string SelectionCheckName => Strings.Get(StringKeys.NotesSelectNote);
}
