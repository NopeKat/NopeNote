using System;
using System.Security.Cryptography;

namespace NopeNote.Core.Security;

/// <summary>
/// 可选应用锁的口令哈希：PBKDF2-SHA256，16 字节盐、32 字节摘要、10 万次迭代。
/// 盐与摘要都以 Base64 存在设置里；校验失败或格式坏了都只回 false。
/// </summary>
public static class PasswordHash
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public static (string Salt, string Hash) Create(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return (Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    public static bool Verify(string password, string? saltText, string? hashText)
    {
        if (password is null ||
            string.IsNullOrWhiteSpace(saltText) ||
            string.IsNullOrWhiteSpace(hashText))
        {
            // 没存过凭据就不该通过：空 Base64 会解出空数组，空对空比较相等。
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(saltText);
            byte[] expected = Convert.FromBase64String(hashText);
            if (salt.Length == 0 || expected.Length == 0)
            {
                return false;
            }

            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, Iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            return false;
        }
    }
}
