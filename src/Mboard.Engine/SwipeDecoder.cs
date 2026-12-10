namespace Mboard.Engine;

public sealed record SwipeCandidate(string Word, double Score);

/// <summary>Parâmetros do reconhecimento. Os valores padrão foram ajustados contra
/// traços sintéticos (ver SwipeAccuracyTests).</summary>
public sealed record SwipeOptions
{
    public int SamplePoints { get; init; } = 40;
    /// <summary>Raio, em teclas, para aceitar a tecla inicial e a final.</summary>
    public double EndRadius { get; init; } = 1.05;
    public double LocationSigma { get; init; } = 0.45;
    public double ShapeSigma { get; init; } = 0.1;
    public double PassSigma { get; init; } = 0.35;
    /// <summary>Folga, em teclas, antes de uma letra não visitada começar a pesar.</summary>
    public double PassSlack { get; init; } = 0.45;
    public double FrequencyWeight { get; init; } = 0.5;
    /// <summary>Quanto o começo e o fim do traço precisam cair na primeira e na última letra.</summary>
    public double EndSigma { get; init; } = 0.5;
    /// <summary>Tolerância (em log da razão) entre o comprimento do traço e o da palavra.</summary>
    public double LengthSigma { get; init; } = 0.2;
}

/// <summary>Reconhecimento de deslize no estilo SHARK2 (Kristensson e Zhai, 2004):
/// compara o traço com o "desenho" ideal de cada palavra no teclado, pela posição
/// e pela forma, e combina com a frequência da palavra.</summary>
public sealed class SwipeDecoder
{
    private readonly Lexicon _lexicon;
    private readonly KeyboardLayout _layout;
    private readonly SwipeOptions _opt;
    private readonly Dictionary<string, Template> _cache = new(StringComparer.Ordinal);

    private sealed record Template(PointD[] Location, PointD[] Shape, PointD[] Keys, double Length);

    public SwipeDecoder(Lexicon lexicon, KeyboardLayout layout, SwipeOptions? options = null)
    {
        _lexicon = lexicon;
        _layout = layout;
        _opt = options ?? new SwipeOptions();
    }

    /// <summary>Traço mínimo, em teclas, para ser tratado como deslize e não como toque.</summary>
    public const double MinSwipeLength = 0.6;

    /// <summary>Teto do bônus externo (aprendizado do usuário) considerado no corte.</summary>
    public const double MaxBonus = 8;
    private const double PruneMargin = 2;

    public IReadOnlyList<SwipeCandidate> Decode(IReadOnlyList<PointD> path, int max = 5, Func<string, double>? bonus = null)
    {
        if (path.Count < 2 || Geometry.PathLength(path) < MinSwipeLength) return Array.Empty<SwipeCandidate>();

        int n = _opt.SamplePoints;
        var input = Geometry.Resample(path, n);
        var inputShape = Geometry.NormalizeShape(input);
        double inputLen = Geometry.PathLength(path);
        var dense = Geometry.Resample(path, Math.Max(n, (int)(inputLen / 0.1) + 2));

        var starts = _layout.Within(path[0], _opt.EndRadius).Select(k => k.Char).ToList();
        var ends = _layout.Within(path[^1], _opt.EndRadius).Select(k => k.Char).ToList();
        if (starts.Count == 0) starts.Add(_layout.Nearest(path[0]).Char);
        if (ends.Count == 0) ends.Add(_layout.Nearest(path[^1]).Char);

        // Melhor entrada por sequência de teclas: palavras que se desenham igual
        // ("e"/"é", "esta"/"está") concorrem só pela frequência.
        var best = new Dictionary<string, (LexEntry Entry, double Score)>(StringComparer.Ordinal);
        var scoredPaths = new Dictionary<string, double>(StringComparer.Ordinal);
        double bestSoFar = double.NegativeInfinity;

        foreach (char s in starts)
            foreach (char e in ends)
                foreach (var entry in _lexicon.ByEnds(s, e))
                {
                    string kp = entry.KeyPath;
                    if (kp.Length < 2) continue;
                    if (!scoredPaths.TryGetValue(kp, out double geo))
                    {
                        var t = GetTemplate(kp);
                        // O dicionário vem em ordem de frequência: a primeira palavra com
                        // este desenho é a mais comum, então serve de teto para as outras.
                        double ceiling = _opt.FrequencyWeight * entry.LogFreq + MaxBonus;
                        geo = double.NegativeInfinity;
                        if (t.Length <= inputLen * 1.8 + 1.5 && t.Length >= inputLen * 0.45 - 1.5)
                        {
                            // Partes baratas primeiro; a de letras visitadas (a mais cara)
                            // só roda para quem ainda pode entrar entre as melhores.
                            double endDist = path[0].DistanceTo(t.Keys[0]) + path[^1].DistanceTo(t.Keys[^1]);
                            double ratio = Math.Log((t.Length + 1) / (inputLen + 1));
                            double loc = Geometry.MeanDistance(input, t.Location);
                            double partial = -0.5 * Sq(loc / _opt.LocationSigma)
                                             - 0.5 * Sq(endDist / _opt.EndSigma)
                                             - 0.5 * Sq(ratio / _opt.LengthSigma);
                            if (partial + ceiling >= bestSoFar - PruneMargin)
                            {
                                double shape = Geometry.MeanDistance(inputShape, t.Shape);
                                partial -= 0.5 * Sq(shape / _opt.ShapeSigma);
                                if (partial + ceiling >= bestSoFar - PruneMargin)
                                {
                                    double pass = PassPenalty(dense, t.Keys);
                                    geo = partial - 0.5 * Sq(pass / _opt.PassSigma);
                                }
                            }
                        }
                        scoredPaths[kp] = geo;
                    }
                    if (double.IsNegativeInfinity(geo)) continue;
                    double score = geo + _opt.FrequencyWeight * entry.LogFreq + (bonus?.Invoke(entry.Word) ?? 0);
                    if (score > bestSoFar) bestSoFar = score;
                    if (!best.TryGetValue(entry.Word.ToLowerInvariant(), out var cur) || score > cur.Score)
                        best[entry.Word.ToLowerInvariant()] = (entry, score);
                }

        return best.Values
            .OrderByDescending(v => v.Score)
            .Take(max)
            .Select(v => new SwipeCandidate(v.Entry.Word, v.Score))
            .ToList();
    }

    private static double Sq(double x) => x * x;

    /// <summary>Soma de quanto o traço deixou de passar perto de cada letra, respeitando a
    /// ordem das letras: cada letra casa com um ponto do traço depois do ponto da anterior.
    /// Programação dinâmica, porque escolher o ponto mais perto letra a letra casa a letra
    /// com uma passagem posterior e estraga as seguintes.</summary>
    private double PassPenalty(PointD[] dense, PointD[] keys)
    {
        int inner = keys.Length - 2;
        if (inner <= 0) return 0;
        int n = dense.Length;
        var prev = new double[n];
        var cur = new double[n];
        for (int k = 1; k <= inner; k++)
        {
            double bestBefore = double.MaxValue;
            for (int i = 0; i < n; i++)
            {
                double before = k == 1 ? 0 : prev[i];
                if (before < bestBefore) bestBefore = before;
                cur[i] = bestBefore + Math.Max(0, dense[i].DistanceTo(keys[k]) - _opt.PassSlack);
            }
            (prev, cur) = (cur, prev);
        }
        double min = double.MaxValue;
        foreach (var v in prev) if (v < min) min = v;
        return min;
    }

    private Template GetTemplate(string keyPath)
    {
        if (_cache.TryGetValue(keyPath, out var t)) return t;
        var keys = _layout.Polyline(keyPath);
        var loc = Geometry.Resample(keys, _opt.SamplePoints);
        t = new Template(loc, Geometry.NormalizeShape(loc), keys, Geometry.PathLength(keys));
        _cache[keyPath] = t;
        return t;
    }
}
