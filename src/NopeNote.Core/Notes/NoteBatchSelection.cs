using System.Collections.Generic;
using System.Linq;

namespace NopeNote.Core.Notes;

/// <summary>
/// 批量模式的勾选口径：数出勾中的条数、判断是否全选，以及“全选”按钮下一步该做什么。
/// 空列表不算全选，全选按钮此时仍是“全选”，但不产生任何变化。
/// </summary>
public static class NoteBatchSelection
{
    public static int Count(IEnumerable<Note> notes)
    {
        return notes.Count(note => note.IsSelected);
    }

    public static bool AreAllSelected(IEnumerable<Note> notes)
    {
        bool any = false;
        foreach (Note note in notes)
        {
            any = true;
            if (!note.IsSelected)
            {
                return false;
            }
        }

        return any;
    }

    /// <summary>全选按钮的下一次点击：已全选则全部取消，否则全部选中。</summary>
    public static void ToggleAll(IEnumerable<Note> notes)
    {
        bool selectAll = !AreAllSelected(notes);
        foreach (Note note in notes)
        {
            note.IsSelected = selectAll;
        }
    }
}
