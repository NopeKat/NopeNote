using System;
using System.Diagnostics;
using System.IO;

namespace NopeNote.Windows.Helpers;

/// <summary>Reveals a conflict copy in File Explorer; the path itself comes from core.</summary>
internal static class ConflictNotice
{
    /// <summary>Opens Explorer with the copy selected, or its folder when missing.</summary>
    internal static bool TryShowInExplorer(string fullPath)
    {
        try
        {
            if (File.Exists(fullPath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{fullPath}\"",
                    UseShellExecute = true,
                });
                return true;
            }

            string? directory = Path.GetDirectoryName(fullPath);
            if (directory is not null && Directory.Exists(directory))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{directory}\"",
                    UseShellExecute = true,
                });
                return true;
            }
        }
        catch (Exception)
        {
            return false;
        }

        return false;
    }
}
