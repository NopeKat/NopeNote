using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NopeNote.Core.Notes;
using System;
using System.IO;
using Windows.System;

namespace NopeNote.Windows.Helpers;

internal static partial class MarkdownRenderer
{
    private static void AddImage(StackPanel panel, string vaultPath, string relativePath, string alt)
    {
        string? localPath = NoteLinks.ResolveVaultPath(vaultPath, relativePath);

        if (localPath is null || !File.Exists(localPath))
        {
            panel.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(alt) ? relativePath : alt,
                Foreground = ResourceBrush("TextFillColorSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
            });
            return;
        }

        var bitmap = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(
            new Uri("file:///" + localPath.Replace('\\', '/')));
        panel.Children.Add(new Image
        {
            Source = bitmap,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            MaxHeight = 360,
        });
    }

    private static void AddFileLink(StackPanel panel, string vaultPath, string text, string relativePath)
    {
        string? localPath = NoteLinks.ResolveVaultPath(vaultPath, relativePath);

        HyperlinkButton link = new()
        {
            Content = text,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        link.Click += async (_, _) =>
        {
            if (localPath is not null && File.Exists(localPath))
            {
                await Launcher.LaunchFileAsync(
                    await global::Windows.Storage.StorageFile.GetFileFromPathAsync(localPath));
            }
        };

        panel.Children.Add(link);
    }
}
