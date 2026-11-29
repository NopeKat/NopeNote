using System;
using System.IO;
using System.Threading.Tasks;
using NopeNote.Core.Vault;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace NopeNote.Windows.Services;

/// <summary>
/// Turns dropped files and clipboard images into streams. Hashing, naming,
/// dedup and the write itself belong to the vault store, so this helper never
/// builds a path inside the vault.
/// </summary>
internal static class AttachmentStore
{
    internal static async Task<string> SaveFileAsync(IVaultStore store, StorageFile file)
    {
        using Stream source = await file.OpenStreamForReadAsync();
        AttachmentWriteResult result = await store.SaveAttachmentAsync(
            source,
            Path.GetExtension(file.Name));
        return result.Reference;
    }

    internal static async Task<string?> SaveClipboardImageAsync(IVaultStore store)
    {
        DataPackageView content = Clipboard.GetContent();
        if (!content.Contains(StandardDataFormats.Bitmap))
        {
            return null;
        }

        RandomAccessStreamReference reference = await content.GetBitmapAsync();
        using IRandomAccessStream input = await reference.OpenReadAsync();
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(input);

        using InMemoryRandomAccessStream output = new();
        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
        var pixels = await decoder.GetPixelDataAsync();
        encoder.SetPixelData(
            decoder.BitmapPixelFormat,
            decoder.BitmapAlphaMode,
            decoder.PixelWidth,
            decoder.PixelHeight,
            decoder.DpiX,
            decoder.DpiY,
            pixels.DetachPixelData());
        await encoder.FlushAsync();

        output.Seek(0);
        using Stream source = output.AsStreamForRead();
        AttachmentWriteResult result = await store.SaveAttachmentAsync(source, ".png");
        return result.Reference;
    }
}
