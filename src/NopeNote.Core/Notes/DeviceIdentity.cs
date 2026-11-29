using System;
using System.Security.Cryptography;

namespace NopeNote.Core.Notes;

/// <summary>
/// 冲突副本命名用的设备标识：8 位小写字母或数字。
/// 只有形状规则在这里，落盘由宿主负责。
/// </summary>
public static class DeviceIdentity
{
    private const int Length = 8;

    private const string Alphabet = "0123456789abcdefghijklmnopqrstuvwxyz";

    public static bool IsValid(string? value)
    {
        if (value is null || value.Length != Length)
        {
            return false;
        }

        foreach (char character in value)
        {
            bool digit = character >= '0' && character <= '9';
            bool lowerCase = character >= 'a' && character <= 'z';
            if (!digit && !lowerCase)
            {
                return false;
            }
        }

        return true;
    }

    public static string Generate()
    {
        char[] buffer = new char[Length];
        for (int index = 0; index < buffer.Length; index++)
        {
            buffer[index] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(buffer);
    }
}
