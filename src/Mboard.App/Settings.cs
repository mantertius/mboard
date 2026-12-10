using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Mboard.App;

public sealed class Settings
{
    public string Language { get; set; } = "pt-BR";
    public double KeySize { get; set; } = 60;
    public double? Left { get; set; }
    public double? Top { get; set; }
    public bool ShowExtras { get; set; } = true;
    public bool AutoCorrect { get; set; } = true;

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "mboard4win");

    private static string FilePath => Path.Combine(Folder, "settings.json");
    public static string UserModelPath => Path.Combine(Folder, "user.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch (Exception) { /* arquivo corrompido: volta ao padrão */ }
        return new Settings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "mboard4win";

    public static bool StartWithWindows
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(RunName) is string;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue(RunName, false);
        }
    }
}
