using Mboard.Engine;

namespace Mboard.Engine.Tests;

/// <summary>Dicionários embutidos carregados uma vez para a suíte toda.</summary>
public static class Fixtures
{
    private static readonly Lazy<Lexicon> _pt = new(() => Lexicon.LoadEmbedded("pt-BR"));
    private static readonly Lazy<Lexicon> _en = new(() => Lexicon.LoadEmbedded("en"));

    public static Lexicon Pt => _pt.Value;
    public static Lexicon En => _en.Value;
    public static KeyboardLayout Layout => KeyboardLayout.Qwerty;

    /// <summary>Traço ideal: passa exatamente pelo centro de cada tecla da palavra.</summary>
    public static List<PointD> IdealPath(string word)
    {
        var keys = Layout.Polyline(TextUtil.KeyPath(word));
        var pts = new List<PointD>();
        for (int i = 0; i < keys.Length - 1; i++)
            for (int s = 0; s < 10; s++)
                pts.Add(keys[i] + (keys[i + 1] - keys[i]) * (s / 10.0));
        pts.Add(keys[^1]);
        return pts;
    }

    /// <summary>Traço imitando a mão: cada canto deslocado ao acaso, cantos arredondados
    /// por média móvel e tremor leve em cada ponto.</summary>
    public static List<PointD> HumanPath(string word, Random rng, double cornerNoise = 0.28, double jitter = 0.04)
    {
        var keys = Layout.Polyline(TextUtil.KeyPath(word));
        var corners = keys.Select(k => k + new PointD(Gauss(rng) * cornerNoise, Gauss(rng) * cornerNoise * 0.8)).ToArray();
        var raw = new List<PointD>();
        for (int i = 0; i < corners.Length - 1; i++)
        {
            int steps = Math.Max(4, (int)(corners[i].DistanceTo(corners[i + 1]) / 0.08));
            for (int s = 0; s < steps; s++)
                raw.Add(corners[i] + (corners[i + 1] - corners[i]) * (s / (double)steps));
        }
        raw.Add(corners[^1]);
        const int w = 3;
        var smooth = new List<PointD>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
        {
            int a = Math.Max(0, i - w), b = Math.Min(raw.Count - 1, i + w);
            double x = 0, y = 0;
            for (int j = a; j <= b; j++) { x += raw[j].X; y += raw[j].Y; }
            int n = b - a + 1;
            smooth.Add(new PointD(x / n + Gauss(rng) * jitter, y / n + Gauss(rng) * jitter));
        }
        return smooth;
    }

    public static double Gauss(Random rng)
    {
        double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
    }

    public static TypingSession Session(Lexicon lex, UserModel? user = null)
    {
        user ??= new UserModel();
        var dec = new SwipeDecoder(lex, Layout);
        var sug = new Suggester(lex, Layout, user);
        return new TypingSession(() => dec, () => sug, user);
    }

    /// <summary>Aplica as operações sobre um texto, como a janela de destino faria.</summary>
    public static string Apply(string text, EditOp op)
    {
        int n = Math.Min(op.Backspaces, text.Length);
        text = text[..^n] + op.Text;
        if (op.PressEnter) text += "\n";
        return text;
    }
}
