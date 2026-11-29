using NopeNote.Core.Vault;
using NopeNote.Windows.Helpers;
using System;

namespace NopeNote.Windows.Views;

public sealed class TrashItem
{
    public TrashItem(TrashNoteSummary summary)
    {
        Id = summary.Id;
        Title = NoteTitle.Display(summary.Title);
        IsAvailable = summary.IsAvailable;
        Details = Strings.Format(
            "TrashItemDetails",
            summary.DeletedAt.LocalDateTime.ToString("g"),
            summary.Updated.LocalDateTime.ToString("g"));
    }

    public Guid Id { get; }

    public string Title { get; }

    public bool IsAvailable { get; }

    public string Details { get; }
}
