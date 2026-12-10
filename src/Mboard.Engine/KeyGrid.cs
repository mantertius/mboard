namespace Mboard.Engine;

public enum KeyKind
{
    Letter, Punctuation, Symbol, Shift, Backspace, Space, Enter, Layer, Language,
    Suggestion, Grip, Menu, Hide, Modifier, Special
}

/// <summary>Retângulo em unidades de tecla. Y conta a partir do topo do teclado inteiro.</summary>
public readonly record struct RectD(double X, double Y, double W, double H)
{
    public bool Contains(PointD p) => p.X >= X && p.X < X + W && p.Y >= Y && p.Y < Y + H;
    public PointD Center => new(X + W / 2, Y + H / 2);
}

/// <summary>Tecla desenhável. <see cref="Value"/> é o texto ou o código da tecla:
/// letra, símbolo, índice da sugestão, nome do modificador ou da tecla especial.</summary>
public sealed record KeyDef(string Label, KeyKind Kind, RectD Rect, string Value = "");

public enum Layer { Letters, Symbols }

/// <summary>Disposição completa do teclado na tela: faixa de sugestões, linha de teclas
/// de PC (opcional) e as quatro linhas principais. As letras ficam nas mesmas posições
/// de <see cref="KeyboardLayout"/>, deslocadas por <see cref="MainTop"/>.</summary>
public sealed class KeyGrid
{
    public const double StripHeight = 0.72;
    public const double ExtrasHeight = 0.72;
    public const double NumberRowHeight = 0.8;

    public bool ShowExtras { get; }
    public bool NumberRow { get; }
    public double MainTop { get; }
    public double TotalHeight => MainTop + 4;
    public IReadOnlyList<KeyDef> Keys { get; }
    public Layer Layer { get; }

    public KeyGrid(Layer layer, bool showExtras, bool numberRow = false)
    {
        Layer = layer;
        ShowExtras = showExtras;
        NumberRow = numberRow;
        MainTop = StripHeight + (showExtras ? ExtrasHeight : 0) + (numberRow ? NumberRowHeight : 0);
        var keys = new List<KeyDef>();

        keys.Add(new("", KeyKind.Grip, new RectD(0, 0, 0.7, StripHeight)));
        double sw = (10 - 0.7 - 1.4) / 3;
        for (int i = 0; i < 3; i++)
            keys.Add(new("", KeyKind.Suggestion, new RectD(0.7 + i * sw, 0, sw, StripHeight), i.ToString()));
        keys.Add(new("...", KeyKind.Menu, new RectD(8.6, 0, 0.7, StripHeight)));
        keys.Add(new("x", KeyKind.Hide, new RectD(9.3, 0, 0.7, StripHeight)));

        if (showExtras)
        {
            double y = StripHeight;
            (string Label, KeyKind Kind, string Value)[] extras =
            {
                ("Esc", KeyKind.Special, "esc"), ("Tab", KeyKind.Special, "tab"),
                ("Ctrl", KeyKind.Modifier, "ctrl"), ("Alt", KeyKind.Modifier, "alt"),
                ("Win", KeyKind.Modifier, "win"), ("<", KeyKind.Special, "left"),
                ("^", KeyKind.Special, "up"), ("v", KeyKind.Special, "down"),
                (">", KeyKind.Special, "right"), ("Del", KeyKind.Special, "del"),
            };
            for (int i = 0; i < extras.Length; i++)
                keys.Add(new(extras[i].Label, extras[i].Kind, new RectD(i, y, 1, ExtrasHeight), extras[i].Value));
        }

        if (numberRow)
        {
            double y = StripHeight + (showExtras ? ExtrasHeight : 0);
            string digits = "1234567890";
            for (int i = 0; i < 10; i++)
                keys.Add(new(digits[i].ToString(), KeyKind.Symbol, new RectD(i, y, 1, NumberRowHeight), digits[i].ToString()));
        }

        double top = MainTop;
        if (layer == Layer.Letters)
        {
            var l = KeyboardLayout.Qwerty;
            for (int r = 0; r < 3; r++)
            {
                string row = l.RowStrings[r];
                for (int i = 0; i < row.Length; i++)
                    keys.Add(new(row[i].ToString(), KeyKind.Letter, new RectD(l.RowOffsets[r] + i, top + r, 1, 1), row[i].ToString()));
            }
            keys.Add(new("Shift", KeyKind.Shift, new RectD(0, top + 2, 1.5, 1)));
        }
        else
        {
            string digits = "1234567890";
            for (int i = 0; i < 10; i++)
                keys.Add(new(digits[i].ToString(), KeyKind.Symbol, new RectD(i, top, 1, 1), digits[i].ToString()));
            string row1 = "@#$_&-+()/";
            for (int i = 0; i < 10; i++)
                keys.Add(new(row1[i].ToString(), KeyKind.Symbol, new RectD(i, top + 1, 1, 1), row1[i].ToString()));
            keys.Add(new("*", KeyKind.Symbol, new RectD(0, top + 2, 1.5, 1), "*"));
            string row2 = "\"':;!?";
            for (int i = 0; i < row2.Length; i++)
            {
                char c = row2[i];
                var kind = c is ':' or ';' or '!' or '?' ? KeyKind.Punctuation : KeyKind.Symbol;
                keys.Add(new(c.ToString(), kind, new RectD(1.5 + i, top + 2, 1, 1), c.ToString()));
            }
            keys.Add(new("%", KeyKind.Symbol, new RectD(7.5, top + 2, 1, 1), "%"));
        }
        keys.Add(new("Apagar", KeyKind.Backspace, new RectD(8.5, top + 2, 1.5, 1)));

        keys.Add(new(layer == Layer.Letters ? "?123" : "ABC", KeyKind.Layer, new RectD(0, top + 3, 1.5, 1)));
        keys.Add(new(",", KeyKind.Punctuation, new RectD(1.5, top + 3, 1, 1), ","));
        keys.Add(new("", KeyKind.Language, new RectD(2.5, top + 3, 1, 1)));
        keys.Add(new("", KeyKind.Space, new RectD(3.5, top + 3, 4, 1)));
        keys.Add(new(".", KeyKind.Punctuation, new RectD(7.5, top + 3, 1, 1), "."));
        keys.Add(new("Enter", KeyKind.Enter, new RectD(8.5, top + 3, 1.5, 1)));
        Keys = keys;
    }

    public KeyDef? HitTest(PointD p)
    {
        foreach (var k in Keys) if (k.Rect.Contains(p)) return k;
        return null;
    }

    /// <summary>Converte do sistema do teclado inteiro para o de <see cref="KeyboardLayout"/>.</summary>
    public PointD ToLetterSpace(PointD p) => new(p.X, p.Y - MainTop);

    /// <summary>Letras com acento oferecidas ao segurar a tecla.</summary>
    public static IReadOnlyList<string> Variants(char c) => char.ToLowerInvariant(c) switch
    {
        'a' => new[] { "á", "ã", "â", "à" },
        'e' => new[] { "é", "ê" },
        'i' => new[] { "í" },
        'o' => new[] { "ó", "õ", "ô" },
        'u' => new[] { "ú", "ü" },
        'c' => new[] { "ç" },
        'n' => new[] { "ñ" },
        _ => Array.Empty<string>(),
    };
}
