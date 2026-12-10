namespace Mboard.Engine;

/// <summary>Atalho escrito como texto ("Ctrl+Alt+K", "Win+Shift+F9").</summary>
public readonly record struct HotkeyText(bool Ctrl, bool Alt, bool Shift, bool Win, uint VirtualKey, string KeyName)
{
    public static bool TryParse(string? text, out HotkeyText result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        bool ctrl = false, alt = false, shift = false, win = false;
        uint vk = 0;
        string name = "";
        foreach (var raw in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string p = raw.ToUpperInvariant();
            switch (p)
            {
                case "CTRL": case "CONTROL": ctrl = true; continue;
                case "ALT": alt = true; continue;
                case "SHIFT": shift = true; continue;
                case "WIN": case "WINDOWS": win = true; continue;
            }
            if (vk != 0) return false; // duas teclas comuns
            if (p.Length == 1 && (char.IsAsciiLetterUpper(p[0]) || char.IsAsciiDigit(p[0]))) vk = p[0];
            else if (p.Length >= 2 && p[0] == 'F' && int.TryParse(p[1..], out int f) && f is >= 1 and <= 24) vk = (uint)(0x70 + f - 1);
            else if (p == "ESPACO" || p == "ESPAÇO" || p == "SPACE") vk = 0x20;
            else return false;
            name = p;
        }
        // Sem modificador, o atalho roubaria uma tecla comum (exceto teclas F).
        bool anyMod = ctrl || alt || shift || win;
        if (vk == 0 || (!anyMod && vk < 0x70)) return false;
        result = new HotkeyText(ctrl, alt, shift, win, vk, name);
        return true;
    }
}
