using NopeNote.Core.Vault;

namespace NopeNote.Windows.Helpers;

/// <summary>Turns a language-neutral <see cref="VaultProblem"/> into localized UI text.</summary>
internal static class VaultProblemText
{
    internal static string Describe(VaultOpenResult result)
    {
        return result.Problem switch
        {
            VaultProblem.DirectoryMissing => Strings.Get(StringKeys.VaultProblemDirectoryMissing),
            VaultProblem.FormatInvalid => Strings.Format(StringKeys.VaultProblemFormatInvalid, result.Detail ?? string.Empty),
            VaultProblem.SchemaMismatch => Strings.Format(StringKeys.VaultProblemSchemaMismatch, result.Detail ?? string.Empty),
            VaultProblem.FormatVersionTooNew => Strings.Format(StringKeys.VaultProblemFormatVersionTooNew, result.Detail ?? string.Empty),
            VaultProblem.Encrypted => Strings.Get(StringKeys.VaultProblemEncrypted),
            VaultProblem.ProbeFailed => Strings.Format(StringKeys.VaultProblemProbeFailed, result.Detail ?? string.Empty),
            VaultProblem.GitInvalid => Strings.Get(StringKeys.VaultProblemGitInvalid),
            _ => Strings.Get(StringKeys.VaultProblemOpened),
        };
    }
}
