using System.Security.Cryptography;
using System.Text;

namespace NopeNote.Core.Vault;

/// <summary>Outcome of an attachment write: the stored file name, the reference
/// to put in a note, the content hash used for dedup, and whether the file was
/// actually created (false when identical content was already present).</summary>
public sealed record AttachmentWriteResult(string Name, string Reference, string Sha256, bool Created);

/// <summary>
/// Hashes an attachment stream into the vault's content-addressed folder.
/// The work runs inside the shared <see cref="VaultStorage"/> gate, so an
/// attachment write cannot interleave with a note or trash write.
/// </summary>
internal sealed class AttachmentFileStore
{
    private readonly VaultStorage _storage;

    internal AttachmentFileStore(VaultStorage storage)
    {
        _storage = storage;
    }

    internal Task<AttachmentWriteResult> WriteAsync(
        Stream content,
        string extension,
        CancellationToken cancellationToken)
        => _storage.RunAsync(
            token => Write(content, extension, token),
            VaultStorage.WriteTimeout,
            cancellationToken);

    private AttachmentWriteResult Write(Stream content, string extension, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        _storage.EnsureWritable();
        cancellationToken.ThrowIfCancellationRequested();

        string tempRoot = Path.Combine(_storage.RootPath, ".tmp");
        Directory.CreateDirectory(tempRoot);
        string tempPath = Path.Combine(tempRoot, Guid.NewGuid().ToString("N") + ".tmp");

        try
        {
            string hash = WriteTemp(content, tempPath, cancellationToken);
            string name = ComposeName(hash, extension);
            string destination = Path.Combine(_storage.RootPath, VaultLayout.AttachmentsDirectory);
            Directory.CreateDirectory(destination);
            string path = Path.Combine(destination, name);

            bool created = !File.Exists(path);
            if (created)
            {
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(tempPath, path);
            }

            return new AttachmentWriteResult(
                name,
                $"{VaultLayout.AttachmentReferencePrefix}/{name}",
                hash,
                created);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static string WriteTemp(Stream source, string tempPath, CancellationToken cancellationToken)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using FileStream target = new(
            tempPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: false);

        byte[] buffer = new byte[81920];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int read = source.Read(buffer, 0, buffer.Length);
            if (read == 0)
            {
                break;
            }

            hash.AppendData(buffer, 0, read);
            target.Write(buffer, 0, read);
        }

        target.Flush(flushToDisk: true);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    /// <summary>Keeps the extension short and lower-case, as the layout requires.</summary>
    private static string ComposeName(string hash, string extension)
    {
        string source = extension.TrimStart('.').ToLowerInvariant();
        var builder = new StringBuilder(source.Length);
        foreach (char character in source)
        {
            bool digit = character >= '0' && character <= '9';
            bool lowerCase = character >= 'a' && character <= 'z';
            if (digit || lowerCase)
            {
                builder.Append(character);
            }

            if (builder.Length == 12)
            {
                break;
            }
        }

        string suffix = builder.Length == 0 ? "bin" : builder.ToString();
        return $"{hash}.{suffix}";
    }
}
