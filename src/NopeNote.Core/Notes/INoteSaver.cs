using System.Threading.Tasks;

namespace NopeNote.Core.Notes;

/// <summary>保存队列真正执行写盘的地方；仓储在哪一层由宿主决定。</summary>
public interface INoteSaver
{
    Task SaveAsync(Note note);

    /// <summary>冲突后把草稿基准挪到磁盘最新版，保留编辑器里的文本。</summary>
    Task RefreshBaseAsync(Note note);
}
