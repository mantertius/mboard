using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace Mboard.App;

/// <summary>Cores do teclado. Os temas prontos ficam aqui; "Personalizado" usa as cores
/// escolhidas na tela de personalização.</summary>
public sealed class Theme
{
    public Brush Background { get; private init; } = Brushes.Black;
    public Brush Key { get; private init; } = Brushes.Gray;
    public Brush Special { get; private init; } = Brushes.DimGray;
    public Brush Pressed { get; private init; } = Brushes.LightGray;
    public Brush Accent { get; private init; } = Brushes.Teal;
    public Brush Text { get; private init; } = Brushes.White;
    public Brush Dim { get; private init; } = Brushes.Gray;
    public Brush Trail { get; private init; } = Brushes.Teal;
    public Brush AccentText { get; private init; } = Brushes.White;

    public sealed record Palette(string Background, string Key, string Special, string Text, string Accent);

    public static readonly IReadOnlyDictionary<string, Palette> Presets = new Dictionary<string, Palette>
    {
        ["Escuro"] = new("#1C1D22", "#33353D", "#25272E", "#ECECEE", "#2F9E8F"),
        ["Claro"] = new("#E8EAED", "#FFFFFF", "#CDD1D6", "#202124", "#1A73E8"),
        ["Grafite"] = new("#121212", "#2A2A2A", "#1E1E1E", "#F1F1F1", "#8AB4F8"),
        ["Oceano"] = new("#0E2A3B", "#17405A", "#12344A", "#E6F4FF", "#3FC1E0"),
        ["Floresta"] = new("#13241B", "#1F3A2B", "#192F23", "#E8F5EC", "#5BCB7E"),
        ["Ameixa"] = new("#251A2E", "#3A2848", "#2E203A", "#F3E9FA", "#C58AF9"),
        ["Areia"] = new("#EFE6D8", "#FFF9F0", "#DCCFBC", "#3B3127", "#C46A2E"),
        ["Preto total"] = new("#000000", "#111111", "#000000", "#FFFFFF", "#FFFFFF"),
    };

    public static IEnumerable<string> Names
    {
        get
        {
            foreach (var k in Presets.Keys) yield return k;
            yield return "Personalizado";
        }
    }

    public static Theme From(Settings s)
    {
        var p = Presets.GetValueOrDefault(s.Theme) ?? Presets["Escuro"];
        if (s.Theme == "Personalizado")
            p = new Palette(s.CustomBackground ?? p.Background, s.CustomKey ?? p.Key, s.CustomSpecial ?? p.Special,
                s.CustomText ?? p.Text, s.CustomAccent ?? p.Accent);
        return Build(p);
    }

    public static Theme Build(Palette p)
    {
        Color bg = Parse(p.Background, Color.FromRgb(0x1C, 0x1D, 0x22));
        Color key = Parse(p.Key, Color.FromRgb(0x33, 0x35, 0x3D));
        Color sp = Parse(p.Special, Color.FromRgb(0x25, 0x27, 0x2E));
        Color tx = Parse(p.Text, Colors.White);
        Color ac = Parse(p.Accent, Color.FromRgb(0x2F, 0x9E, 0x8F));
        return new Theme
        {
            Background = Frozen(bg),
            Key = Frozen(key),
            Special = Frozen(sp),
            Pressed = Frozen(Mix(key, tx, 0.22)),
            Accent = Frozen(ac),
            Text = Frozen(tx),
            Dim = Frozen(Mix(tx, bg, 0.4)),
            Trail = Frozen(Color.FromArgb(0xB0, ac.R, ac.G, ac.B)),
            AccentText = Frozen(Luma(ac) > 0.6 ? Colors.Black : Colors.White),
        };
    }

    public static Color Parse(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            var o = ColorConverter.ConvertFromString(hex.Trim().StartsWith('#') ? hex.Trim() : "#" + hex.Trim());
            return o is Color c ? c : fallback;
        }
        catch (Exception) { return fallback; }
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static double Luma(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
