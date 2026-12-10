namespace Mboard.Engine;

/// <summary>Tecla de letra, com centro em unidades de tecla (a linha de cima tem centro y = 0,5).</summary>
public sealed record LetterKey(char Char, PointD Center);

/// <summary>Posição das teclas de letra. O app desenha o teclado a partir daqui, e o
/// reconhecimento do deslize usa as mesmas coordenadas.</summary>
public sealed class KeyboardLayout
{
    public const double Width = 10;
    public const int Rows = 3;

    private readonly Dictionary<char, LetterKey> _byChar = new();

    public IReadOnlyList<LetterKey> Keys { get; }
    public IReadOnlyList<string> RowStrings { get; }
    public IReadOnlyList<double> RowOffsets { get; }

    private KeyboardLayout(string[] rows, double[] offsets)
    {
        RowStrings = rows;
        RowOffsets = offsets;
        var keys = new List<LetterKey>();
        for (int r = 0; r < rows.Length; r++)
            for (int i = 0; i < rows[r].Length; i++)
            {
                var k = new LetterKey(rows[r][i], new PointD(offsets[r] + i + 0.5, r + 0.5));
                keys.Add(k);
                _byChar[k.Char] = k;
            }
        Keys = keys;
    }

    public static KeyboardLayout Qwerty { get; } =
        new(new[] { "qwertyuiop", "asdfghjkl", "zxcvbnm" }, new[] { 0.0, 0.5, 1.5 });

    public LetterKey? Find(char c) => _byChar.GetValueOrDefault(char.ToLowerInvariant(c));

    public LetterKey Nearest(PointD p)
    {
        LetterKey best = Keys[0];
        double bd = double.MaxValue;
        foreach (var k in Keys)
        {
            double d = k.Center.DistanceTo(p);
            if (d < bd) { bd = d; best = k; }
        }
        return best;
    }

    public IEnumerable<LetterKey> Within(PointD p, double radius) =>
        Keys.Where(k => k.Center.DistanceTo(p) <= radius);

    /// <summary>Teclas vizinhas (centro a no máximo 1,2 unidade).</summary>
    public bool AreNeighbors(char a, char b)
    {
        var ka = Find(a); var kb = Find(b);
        if (ka is null || kb is null) return false;
        return ka.Center.DistanceTo(kb.Center) <= 1.2;
    }

    /// <summary>Centros das teclas por onde a palavra passa (letras repetidas em sequência contam uma vez).</summary>
    public PointD[] Polyline(string keyPath)
    {
        var pts = new List<PointD>(keyPath.Length);
        foreach (char c in keyPath)
        {
            var k = Find(c);
            if (k is not null) pts.Add(k.Center);
        }
        return pts.ToArray();
    }
}
