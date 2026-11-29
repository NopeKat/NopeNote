using System;
using System.IO;

namespace NopeNote.Core.Notes;

/// <summary>
/// 冲突副本的位置：存储层给的是仓库相对路径，界面要的是完整路径。
/// 空路径按仓库根处理，已经是完整路径就原样返回。
/// </summary>
public static class NoteConflictPath
{
    public static string Resolve(string? conflictPath, string vaultRoot)
    {
        ArgumentNullException.ThrowIfNull(vaultRoot);

        if (string.IsNullOrWhiteSpace(conflictPath))
        {
            return vaultRoot;
        }

        return Path.IsPathRooted(conflictPath)
            ? conflictPath
            : Path.GetFullPath(Path.Combine(vaultRoot, conflictPath));
    }
}
