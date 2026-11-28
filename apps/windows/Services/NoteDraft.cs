using System;
using System.Threading.Tasks;
using NopeNote.Core.Notes;
using NopeNote.Core.Vault;

namespace NopeNote.Windows.Services;

/// <summary>
/// The optimistic state of one edited note: its id, the last saved body and the
/// revision tokens the store expects. Every editor path (notes page, side window,
/// quick capture) saves and rebases through this object, so conflict handling and
/// create-vs-update live in one place. The draft never touches the UI.
/// </summary>
public sealed class NoteDraft
{
    private Guid? _id;
    private DateTimeOffset _baseUpdated;
    private string _baseHash = string.Empty;
    private string _savedText = string.Empty;

    private NoteDraft(Guid? id, string savedText, DateTimeOffset baseUpdated, string baseHash)
    {
        _id = id;
        _savedText = savedText;
        _baseUpdated = baseUpdated;
        _baseHash = baseHash;
    }

    /// <summary>A note that has never been written; the first save creates it.</summary>
    public static NoteDraft CreateNew()
        => new(null, string.Empty, default, string.Empty);

    /// <summary>Continues a note from what the store just returned.</summary>
    public static NoteDraft Open(NoteDocument document)
        => new(document.Summary.Id, document.Body, document.Summary.Updated, document.ContentHash);

    /// <summary>Restores the baseline when only the summary or a cached body is at hand.</summary>
    public static NoteDraft Resume(Guid id, string savedText, DateTimeOffset updated, string contentHash)
        => new(id, savedText, updated, contentHash);

    public Guid? NoteId => _id;

    public bool IsNew => _id is null;

    public string SavedText => _savedText;

    public DateTimeOffset BaseUpdated => _baseUpdated;

    public string BaseHash => _baseHash;

    public bool IsDirty(string text)
        => IsNew || !string.Equals(text, _savedText, StringComparison.Ordinal);

    /// <summary>Creates or updates the note and adopts whatever the store returns.
    /// <paramref name="folder"/> only applies to the create path.</summary>
    public async Task<NoteDocument> SaveAsync(IVaultStore store, string text, string? folder = null)
    {
        NoteDocument document = _id is null
            ? await store.CreateNoteAsync(string.Empty, text, folder: folder)
            : await store.UpdateNoteAsync(
                _id.Value,
                text,
                expectedUpdated: _baseUpdated,
                expectedHash: _baseHash);

        Accept(document);
        return document;
    }

    /// <summary>
    /// After a conflict copy, moves the baseline to what is now on disk and keeps
    /// the caller's unsaved text. The next explicit save then wins instead of
    /// colliding with the same old revision again.
    /// </summary>
    public async Task<NoteDocument?> RebaseAsync(IVaultStore store)
    {
        if (_id is null)
        {
            return null;
        }

        NoteDocument? current = await store.ReadNoteAsync(_id.Value);
        if (current is not null)
        {
            Accept(current);
        }

        return current;
    }

    /// <summary>Adopts an externally produced revision, e.g. a restored snapshot.</summary>
    public void Accept(NoteDocument document)
    {
        _id = document.Summary.Id;
        _baseUpdated = document.Summary.Updated;
        _baseHash = document.ContentHash;
        _savedText = document.Body;
    }
}
