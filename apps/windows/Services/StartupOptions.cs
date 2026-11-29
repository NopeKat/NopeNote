using System;
using System.Collections.Generic;
using System.IO;

namespace NopeNote.Windows.Services;

/// <summary>
/// 启动参数：把设置文件和仓库指到别处，供调试与自动化测试使用。
/// 只认 <c>--settings &lt;文件&gt;</c> 与 <c>--vault &lt;目录&gt;</c>，其余参数忽略。
/// </summary>
public sealed class StartupOptions
{
    /// <summary>替代的 settings.json 路径；null 表示用 %LOCALAPPDATA%\NopeNote\settings.json。</summary>
    public string? SettingsPath { get; private init; }

    /// <summary>本次运行使用的仓库路径；null 表示沿用设置里的值。</summary>
    public string? VaultPath { get; private init; }

    public static StartupOptions Empty { get; } = new();

    public static StartupOptions FromCommandLine() => Parse(Environment.GetCommandLineArgs());

    internal static StartupOptions Parse(IReadOnlyList<string> args)
    {
        string? settings = null;
        string? vault = null;

        for (int i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--settings" when i + 1 < args.Count:
                    settings = args[++i];
                    break;
                case "--vault" when i + 1 < args.Count:
                    vault = args[++i];
                    break;
            }
        }

        return new StartupOptions
        {
            SettingsPath = Normalize(settings),
            VaultPath = Normalize(vault),
        };
    }

    private static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        return Path.GetFullPath(path);
    }
}
