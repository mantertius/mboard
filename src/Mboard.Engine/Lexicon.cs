using System.Reflection;

namespace Mboard.Engine;

public sealed record LexEntry(string Word, string Base, string KeyPath, long Count)
{
    public double LogFreq { get; } = Math.Log(Math.Max(1, Count));
}

/// <summary>Dicionário de um idioma: palavras com frequência, com índices por forma
/// sem acento, por prefixo e por primeira e última tecla.</summary>
public sealed class Lexicon
{
    private readonly List<LexEntry> _entries = new();
    private readonly Dictionary<string, int> _byLower = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<int>> _byBase = new(StringComparer.Ordinal);
    private readonly Dictionary<(char, char), List<int>> _byEnds = new();
    private readonly Dictionary<int, List<int>> _byBaseLength = new();
    private (string Base, int Index)[] _sortedBases = Array.Empty<(string, int)>();
    private bool _sortedDirty = true;

    public string Language { get; }
    public double MaxLogFreq { get; private set; }
    public IReadOnlyList<LexEntry> Entries => _entries;

    public Lexicon(string language) => Language = language;

    public static Lexicon Load(string language, TextReader reader)
    {
        var lex = new Lexicon(language);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            int tab = line.IndexOf('\t');
            if (tab <= 0) continue;
            if (!long.TryParse(line.AsSpan(tab + 1), out long n)) continue;
            lex.Add(line[..tab], n);
        }
        lex.LoadedCount = lex._entries.Count;
        return lex;
    }

    /// <summary>Carrega o dicionário embutido ("pt-BR" ou "en").</summary>
    public static Lexicon LoadEmbedded(string language)
    {
        var asm = typeof(Lexicon).Assembly;
        using var s = asm.GetManifestResourceStream($"Mboard.Engine.data.{language}.tsv")
            ?? throw new ArgumentException($"Idioma sem dicionário: {language}");
        using var r = new StreamReader(s);
        return Load(language, r);
    }

    public static IReadOnlyList<string> EmbeddedLanguages { get; } = new[] { "pt-BR", "en" };

    /// <summary>Acrescenta a palavra; se ela já existe, soma a contagem.</summary>
    public void Add(string word, long count)
    {
        string lower = word.ToLowerInvariant();
        if (_byLower.TryGetValue(lower, out int existing))
        {
            var e = _entries[existing];
            var upd = new LexEntry(e.Word, e.Base, e.KeyPath, e.Count + count);
            _entries[existing] = upd;
            if (upd.LogFreq > MaxLogFreq) MaxLogFreq = upd.LogFreq;
            return;
        }
        string b = TextUtil.Base(word);
        if (b.Length == 0) return;
        string kp = TextUtil.KeyPath(word);
        int idx = _entries.Count;
        var entry = new LexEntry(word, b, kp, count);
        _entries.Add(entry);
        if (entry.LogFreq > MaxLogFreq) MaxLogFreq = entry.LogFreq;
        _byLower[lower] = idx;
        Bucket(_byBase, b).Add(idx);
        if (kp.Length > 0) Bucket(_byEnds, (kp[0], kp[^1])).Add(idx);
        Bucket(_byBaseLength, b.Length).Add(idx);
        _sortedDirty = true;
    }

    private static List<int> Bucket<TK>(Dictionary<TK, List<int>> d, TK key) where TK : notnull
    {
        if (!d.TryGetValue(key, out var l)) d[key] = l = new List<int>();
        return l;
    }

    public bool Contains(string word) => _byLower.ContainsKey(word.ToLowerInvariant());

    public LexEntry? Get(string word) =>
        _byLower.TryGetValue(word.ToLowerInvariant(), out int i) ? _entries[i] : null;

    public IEnumerable<LexEntry> ByBase(string baseForm) =>
        _byBase.TryGetValue(baseForm, out var l) ? l.Select(i => _entries[i]) : Enumerable.Empty<LexEntry>();

    public IEnumerable<LexEntry> ByEnds(char first, char last) =>
        _byEnds.TryGetValue((first, last), out var l) ? l.Select(i => _entries[i]) : Enumerable.Empty<LexEntry>();

    public IEnumerable<LexEntry> ByBaseLength(int length) =>
        _byBaseLength.TryGetValue(length, out var l) ? l.Select(i => _entries[i]) : Enumerable.Empty<LexEntry>();

    /// <summary>Palavras desse tamanho entre as <paramref name="top"/> primeiras do dicionário
    /// (ele vem em ordem de frequência) mais as acrescentadas depois de carregar.</summary>
    public IEnumerable<LexEntry> ByBaseLengthCommon(int length, int top)
    {
        if (!_byBaseLength.TryGetValue(length, out var l)) yield break;
        foreach (int i in l)
            if (i < top || i >= LoadedCount) yield return _entries[i];
    }

    /// <summary>Quantas palavras vieram do arquivo; as seguintes foram aprendidas.</summary>
    public int LoadedCount { get; private set; } = int.MaxValue;

    /// <summary>Posição da palavra na ordem de frequência (0 = mais comum).</summary>
    public int RankOf(string word) => _byLower.TryGetValue(word.ToLowerInvariant(), out int i) ? i : int.MaxValue;

    /// <summary>Palavras cuja forma sem acento começa com <paramref name="basePrefix"/>.</summary>
    public IEnumerable<LexEntry> WithPrefix(string basePrefix)
    {
        if (_sortedDirty)
        {
            _sortedBases = _entries.Select((e, i) => (e.Base, i)).OrderBy(t => t.Base, StringComparer.Ordinal).ToArray();
            _sortedDirty = false;
        }
        int lo = 0, hi = _sortedBases.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (string.CompareOrdinal(_sortedBases[mid].Base, basePrefix) < 0) lo = mid + 1; else hi = mid;
        }
        for (int i = lo; i < _sortedBases.Length && _sortedBases[i].Base.StartsWith(basePrefix, StringComparison.Ordinal); i++)
            yield return _entries[_sortedBases[i].Index];
    }
}
