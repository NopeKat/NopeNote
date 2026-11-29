using NopeNote.Windows.Helpers;
using System;
using System.IO;
using System.Text.Json;

namespace NopeNote.Windows.Services;

/// <summary>
/// settings.json 的读写：原子替换、写失败只记日志、坏文件按默认值处理。
/// 设置项本身由 <see cref="SettingsHelper"/> 持有。
/// </summary>
internal sealed class SettingsFile
{
    private readonly string _path;

    public SettingsFile(string path)
    {
        _path = path;
    }

    public bool Exists => File.Exists(_path);

    /// <summary>读不到或解析失败都返回 null，调用方保留默认值。</summary>
    public SettingsDto? Read()
    {
        if (!File.Exists(_path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(
                File.ReadAllText(_path),
                SettingsJsonContext.Default.SettingsDto);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// 先写临时文件再替换，崩溃时不会留下截断的 settings.json；
    /// 文件被占用或磁盘满时保留内存里的值，只记一条错误。
    /// </summary>
    public void Write(SettingsDto dto)
    {
        string json = JsonSerializer.Serialize(dto, SettingsJsonContext.Default.SettingsDto);
        string tempPath = _path + ".tmp";

        try
        {
            File.WriteAllText(tempPath, json);
            if (File.Exists(_path))
            {
                File.Replace(tempPath, _path, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tempPath, _path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Keep the in-memory settings when the file is locked or the disk is full.
            FileLog.Error("settings write failed", exception);
            try
            {
                File.Delete(tempPath);
            }
            catch (Exception)
            {
            }
        }
    }
}
