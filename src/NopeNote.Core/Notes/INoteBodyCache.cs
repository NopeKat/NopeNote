namespace NopeNote.Core.Notes;

/// <summary>
/// 正文缓存。列表只持有摘要时，模型靠它避免重复读文件；
/// 具体实现由宿主提供（Windows 客户端是落盘的搜索索引）。
/// </summary>
public interface INoteBodyCache
{
    string? TryGetBody(Guid id, DateTimeOffset updated);

    string? TryGetContentHash(Guid id, DateTimeOffset updated);

    void Remember(Guid id, DateTimeOffset updated, string body, string contentHash);
}
