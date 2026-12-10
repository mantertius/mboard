namespace Mboard.Engine;

public enum SuggestionKind { Literal, Completion, Correction, Prediction, SwipeAlternative }

public sealed record Suggestion(string Text, SuggestionKind Kind, bool IsAutocorrect = false);

/// <summary>Sugestões enquanto se digita tecla a tecla: completar a palavra, corrigir
/// erro de digitação (pesando teclas vizinhas) e repor acento ("nao" -> "não").</summary>
public sealed class Suggester
{
    private readonly Lexicon _lex;
    private readonly KeyboardLayout _layout;
    private readonly UserModel _user;

    /// <summary>Quanto cada unidade de distância de edição tira da pontuação.</summary>
    public double CostWeight { get; init; } = 3.2;

    public Suggester(Lexicon lexicon, KeyboardLayout layout, UserModel user)
    {
        _lex = lexicon;
        _layout = layout;
        _user = user;
    }

    /// <summary>Até esta posição no dicionário a palavra é tida como certa e não se corrige.
    /// Abaixo disso ela ainda aparece no deslize e nas sugestões, mas perde para um erro de
    /// digitação de palavra bem mais comum ("teh" existe no corpus e vira "the").</summary>
    public const int CommonRank = 30000;

    /// <summary>Correções só propõem palavras até esta posição (mantém a busca rápida).</summary>
    public const int CorrectionRank = 60000;

    public bool IsKnown(string word) =>
        _user.Knows(word) || (_lex.Get(word) is { } e && (_lex.RankOf(word) < CommonRank || _lex.RankOf(word) >= _lex.LoadedCount));

    private double Score(LexEntry e, string? previous, double cost) =>
        e.LogFreq + _user.NextBonus(previous, e.Word) - CostWeight * cost;

    private static double MaxCost(int length) => length <= 2 ? 0 : length <= 4 ? 1.0 : length <= 7 ? 1.6 : 2.0;

    /// <summary>Correções e acentuações possíveis para a palavra digitada, da melhor para a pior.</summary>
    public IReadOnlyList<(LexEntry Entry, double Cost, double Score)> Corrections(string typed, string? previous, int max = 5)
    {
        string tb = TextUtil.Base(typed);
        if (tb.Length == 0) return Array.Empty<(LexEntry, double, double)>();
        double maxCost = MaxCost(tb.Length);
        var found = new List<(LexEntry, double, double)>();
        var seen = new HashSet<LexEntry>();

        foreach (var e in _lex.ByBase(tb))
            if (!string.Equals(e.Word, typed, StringComparison.OrdinalIgnoreCase) && seen.Add(e))
                found.Add((e, 0, Score(e, previous, 0)));

        if (maxCost > 0)
        {
            for (int len = Math.Max(1, tb.Length - 2); len <= tb.Length + 2; len++)
                foreach (var e in _lex.ByBaseLengthCommon(len, CorrectionRank))
                {
                    if (seen.Contains(e)) continue;
                    double c = EditCost(tb, e.Base, maxCost);
                    if (c <= maxCost && c > 0 && seen.Add(e))
                        found.Add((e, c, Score(e, previous, c)));
                }
        }

        return found.OrderByDescending(f => f.Item3).Take(max).ToList();
    }

    /// <summary>A palavra que deve substituir a digitada ao apertar espaço, ou null para manter.</summary>
    public string? AutocorrectFor(string typed, string? previous)
    {
        if (typed.Length < 2 || IsKnown(typed)) return null;
        if (typed.Any(char.IsDigit)) return null;
        var c = Corrections(typed, previous, 1);
        if (c.Count == 0) return null;
        var (entry, cost, _) = c[0];
        // Correção com custo alto só vale para palavra bem frequente.
        if (cost > 1.0 && entry.LogFreq < 9) return null;
        // A digitada existe, só que rara: troca só por uma muito mais comum.
        if (_lex.Get(typed) is { } own && cost > 0 && entry.LogFreq - own.LogFreq < 4) return null;
        return TextUtil.MatchCase(typed, entry.Word);
    }

    /// <summary>Até <paramref name="max"/> sugestões para a palavra em andamento. A primeira é a principal.</summary>
    public IReadOnlyList<Suggestion> ForWord(string typed, string? previous, int max = 3)
    {
        var result = new List<Suggestion>();
        if (typed.Length == 0) return result;
        string tb = TextUtil.Base(typed);
        string? auto = AutocorrectFor(typed, previous);

        var pool = new List<(string Word, double Score, SuggestionKind Kind)>();
        foreach (var e in _lex.WithPrefix(tb))
        {
            if (string.Equals(e.Word, typed, StringComparison.OrdinalIgnoreCase)) continue;
            double extra = e.Base.Length - tb.Length;
            pool.Add((e.Word, Score(e, previous, 0.15 * extra), extra == 0 ? SuggestionKind.Correction : SuggestionKind.Completion));
        }
        if (tb.Length >= 2)
            foreach (var (e, cost, s) in Corrections(typed, previous, 5))
                pool.Add((e.Word, s, SuggestionKind.Correction));

        if (auto is not null)
        {
            result.Add(new Suggestion(auto, SuggestionKind.Correction, IsAutocorrect: true));
            result.Add(new Suggestion(typed, SuggestionKind.Literal));
        }
        else if (IsKnown(typed) || tb.Length > 0)
        {
            result.Add(new Suggestion(typed, SuggestionKind.Literal));
        }

        foreach (var p in pool.OrderByDescending(p => p.Score))
        {
            if (result.Count >= max) break;
            string w = TextUtil.MatchCase(typed, p.Word);
            if (result.Any(r => string.Equals(r.Text, w, StringComparison.OrdinalIgnoreCase))) continue;
            result.Add(new Suggestion(w, p.Kind));
        }
        return result;
    }

    public IReadOnlyList<Suggestion> NextWords(string? previous, int max = 3) =>
        _user.PredictNext(previous, max).Select(w => new Suggestion(w, SuggestionKind.Prediction)).ToList();

    /// <summary>Distância de edição com pesos: tecla vizinha custa menos, troca de duas
    /// letras seguidas também. Para cedo quando passa de <paramref name="limit"/>.</summary>
    public double EditCost(string a, string b, double limit = double.MaxValue)
    {
        int n = a.Length, m = b.Length;
        if (Math.Abs(n - m) > limit) return Math.Abs(n - m);
        int w = m + 1;
        if (_dp.Length < (n + 1) * w) _dp = new double[(n + 1) * w];
        var d = _dp;
        for (int i = 0; i <= n; i++) d[i * w] = i;
        for (int j = 0; j <= m; j++) d[j] = j;
        for (int i = 1; i <= n; i++)
        {
            double rowMin = double.MaxValue;
            char ai = a[i - 1];
            for (int j = 1; j <= m; j++)
            {
                char bj = b[j - 1];
                double sub = ai == bj ? 0 : Neighbors(ai, bj) ? 0.6 : 1.0;
                double v = Math.Min(Math.Min(d[(i - 1) * w + j] + 1, d[i * w + j - 1] + 1), d[(i - 1) * w + j - 1] + sub);
                if (i > 1 && j > 1 && ai == b[j - 2] && a[i - 2] == bj)
                    v = Math.Min(v, d[(i - 2) * w + j - 2] + 0.7);
                // Letra dobrada a mais ou a menos ("aqui" / "aquii") é erro comum: custa pouco.
                if (j > 1 && bj == b[j - 2] && ai == bj)
                    v = Math.Min(v, d[i * w + j - 1] + 0.5);
                if (i > 1 && ai == a[i - 2] && bj == ai)
                    v = Math.Min(v, d[(i - 1) * w + j] + 0.5);
                d[i * w + j] = v;
                if (v < rowMin) rowMin = v;
            }
            if (rowMin > limit) return rowMin;
        }
        return d[n * w + m];
    }

    private double[] _dp = new double[256];
    private readonly bool[,] _neighbors = new bool[26, 26];
    private bool _neighborsReady;

    private bool Neighbors(char x, char y)
    {
        if (x < 'a' || x > 'z' || y < 'a' || y > 'z') return false;
        if (!_neighborsReady)
        {
            for (char p = 'a'; p <= 'z'; p++)
                for (char q = 'a'; q <= 'z'; q++)
                    _neighbors[p - 'a', q - 'a'] = p != q && _layout.AreNeighbors(p, q);
            _neighborsReady = true;
        }
        return _neighbors[x - 'a', y - 'a'];
    }
}
