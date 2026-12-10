using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Mboard.App;

public sealed class Settings
{
    // Idioma e digitação
    public string Language { get; set; } = "pt-BR";
    public bool AutoCorrect { get; set; } = true;
    public bool AutoCapitalize { get; set; } = true;
    public bool DoubleSpacePeriod { get; set; } = true;
    public bool GestureTyping { get; set; } = true;
    public bool ReadContext { get; set; } = true;
    public int LongPressMs { get; set; } = 420;

    // Teclado
    public double KeySize { get; set; } = 60;
    public double KeyHeightRatio { get; set; } = 1.05;
    public bool ShowExtras { get; set; } = true;
    public bool NumberRow { get; set; }
    public double? Left { get; set; }
    public double? Top { get; set; }

    // Aparência
    public string Theme { get; set; } = "Escuro";
    public string? CustomBackground { get; set; }
    public string? CustomKey { get; set; }
    public string? CustomSpecial { get; set; }
    public string? CustomText { get; set; }
    public string? CustomAccent { get; set; }
    public double KeyRadius { get; set; } = 6;
    public double KeyGap { get; set; } = 3;
    public double FontScale { get; set; } = 1.0;
    public bool KeyBorders { get; set; } = true;
    public bool ShowTrail { get; set; } = true;
    public bool KeyPopup { get; set; } = true;

    // Transparência
    public double Opacity { get; set; } = 1.0;
    public bool IdleFade { get; set; } = true;
    public double IdleSeconds { get; set; } = 6;
    public double IdleOpacity { get; set; } = 0.35;
    /// <summary>Segundo estágio: depois deste tempo parado, o teclado recolhe no botão flutuante.</summary>
    public bool IdleCollapse { get; set; } = true;
    public double IdleCollapseSeconds { get; set; } = 30;

    // Mostrar o teclado
    public bool ShowBubble { get; set; } = true;
    public double? BubbleLeft { get; set; }
    public double? BubbleTop { get; set; }
    public string Hotkey { get; set; } = "Ctrl+Alt+K";

    // Atualizações
    public bool CheckUpdates { get; set; } = true;
    public string? SkippedVersion { get; set; }

    /// <summary>Disparado depois de qualquer mudança feita pela tela de personalização.</summary>
    public event Action? Changed;

    public void NotifyChanged()
    {
        Save();
        Changed?.Invoke();
    }

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "mboard4win");

    private static string FilePath => Path.Combine(Folder, "settings.json");

    public static string UserModelPath(string language) => Path.Combine(Folder, $"user-{language}.json");

    /// <summary>Arquivo de aprendizado da versão 0.1 (um só para os dois idiomas).</summary>
    public static string LegacyUserModelPath => Path.Combine(Folder, "user.json");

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
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { /* disco cheio ou sem permissão: segue com o que está na memória */ }
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "mboard4win";

    public static bool StartWithWindows
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(RunKey);
                return k?.GetValue(RunName) is string;
            }
            catch (Exception) { return false; }
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue(RunName, false);
        }
    }
}
