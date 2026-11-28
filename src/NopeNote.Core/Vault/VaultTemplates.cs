using System.Text;

namespace NopeNote.Core.Vault;

/// <summary>
/// User templates under <c>.meta/templates</c>. The service owns the location,
/// the one-time move of the old root-level <c>.templates</c> folder, name
/// sanitising and the atomic write, so callers never build vault paths.
/// Template files are app metadata, not vault content: they have no history,
/// no attachment references and no fixed commit message.
/// </summary>
public static class VaultTemplates
{
    private const string LegacyDirectory = ".templates";
    private const string Extension = ".md";
    private const int MaxNameLength = 80;

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static Task<IReadOnlyList<string>> ListAsync(
        IVaultStore store,
        CancellationToken cancellationToken = default)
        => Task.Run(() => List(store), cancellationToken);

    public static Task<string?> ReadAsync(
        IVaultStore store,
        string name,
        CancellationToken cancellationToken = default)
        => Task.Run(() => Read(store, name), cancellationToken);

    public static Task SaveAsync(
        IVaultStore store,
        string name,
        string body,
        CancellationToken cancellationToken = default)
        => Task.Run(() => Save(store, name, body), cancellationToken);

    /// <summary>Replaces characters that a file name cannot carry on any target
    /// platform and trims the result; the caller decides what to do when empty.</summary>
    public static string SanitizeName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var builder = new StringBuilder(name.Length);
        foreach (char character in name.Trim())
        {
            bool invalid = character < ' ' || "<>:\"/\\|?*".IndexOf(character) >= 0;
            builder.Append(invalid ? '-' : character);
            if (builder.Length == MaxNameLength)
            {
                break;
            }
        }

        return builder.ToString().Trim().TrimEnd('.');
    }

    private static IReadOnlyList<string> List(IVaultStore store)
    {
        Prepare(store);
        string directory = DirectoryPath(store);
        if (!Directory.Exists(directory))
        {
            return Array.Empty<string>();
        }

        var names = new List<string>();
        foreach (string path in Directory.EnumerateFiles(directory, "*" + Extension))
        {
            names.Add(Path.GetFileNameWithoutExtension(path));
        }

        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    private static string? Read(IVaultStore store, string name)
    {
        Prepare(store);
        string? path = PathFor(store, name);
        return path is not null && File.Exists(path) ? File.ReadAllText(path) : null;
    }

    private static void Save(IVaultStore store, string name, string body)
    {
        if (!store.Capabilities.Writable)
        {
            throw new VaultReadOnlyException("vault was opened read-only; templates cannot be saved.");
        }

        string sanitized = SanitizeName(name);
        if (sanitized.Length == 0)
        {
            throw new ArgumentException("template name is empty.", nameof(name));
        }

        Prepare(store);
        string path = Path.Combine(DirectoryPath(store), sanitized + Extension);
        string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            File.WriteAllText(temporary, body, Utf8NoBom);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>Creates the folder and moves templates left in the old root-level
    /// directory. Read-only vaults skip both because nothing may be written.</summary>
    private static void Prepare(IVaultStore store)
    {
        if (!store.Capabilities.Writable)
        {
            return;
        }

        string directory = DirectoryPath(store);
        Directory.CreateDirectory(directory);

        string legacy = Path.Combine(store.RootPath, LegacyDirectory);
        if (!Directory.Exists(legacy))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(legacy, "*" + Extension))
        {
            File.Move(file, Path.Combine(directory, Path.GetFileName(file)), overwrite: true);
        }

        if (!Directory.EnumerateFileSystemEntries(legacy).Any())
        {
            Directory.Delete(legacy);
        }
    }

    private static string DirectoryPath(IVaultStore store)
        => VaultLayout.ToSystemPath(store.RootPath, VaultLayout.TemplatesDirectory);

    /// <summary>Accepts only a plain, already-sanitized name; anything else reads as missing.</summary>
    private static string? PathFor(IVaultStore store, string name)
    {
        if (name.Length == 0 || !string.Equals(SanitizeName(name), name, StringComparison.Ordinal))
        {
            return null;
        }

        return Path.Combine(DirectoryPath(store), name + Extension);
    }
}
