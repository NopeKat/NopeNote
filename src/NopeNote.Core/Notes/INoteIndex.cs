using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NopeNote.Core.Notes;

/// <summary>
/// 列表加载用到的索引：正文缓存之外，还要知道仓库根、笔记数和落盘时机。
/// Windows 客户端的实现是写盘的搜索索引；测试里可以换成内存版。
/// </summary>
public interface INoteIndex : INoteBodyCache
{
    void Configure(string vaultRoot, int noteCount);

    void Prune(HashSet<Guid> keep);

    Task SaveAsync();
}
