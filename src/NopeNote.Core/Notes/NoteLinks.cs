using System;
using System.IO;
using NopeNote.Core.Vault;

namespace NopeNote.Core.Notes;

/// <summary>把笔记里的相对链接映射成仓库内的真实路径，越出仓库的一律拒绝。</summary>
public static class NoteLinks
{
    /// <summary>
    /// 附件按规范写成相对笔记文件的 <c>../atts/&lt;sha256&gt;.png</c>，
    /// 这里映射到 <c>.vault/atts</c>；结果必须落在仓库内，否则返回 null。
    /// </summary>
    public static string? ResolveVaultPath(string vaultPath, string relativePath)
    {
        string relative = relativePath.Trim().Replace('\\', '/');
        string attachmentPrefix = VaultLayout.AttachmentReferencePrefix + "/";
        if (relative.StartsWith(attachmentPrefix, StringComparison.OrdinalIgnoreCase))
        {
            relative = VaultLayout.AttachmentsDirectory + "/" + relative[attachmentPrefix.Length..];
        }

        string root = Path.GetFullPath(vaultPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string localPath = Path.GetFullPath(
            Path.Combine(vaultPath, relative.Replace('/', Path.DirectorySeparatorChar)));
        return localPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            ? localPath
            : null;
    }
}
