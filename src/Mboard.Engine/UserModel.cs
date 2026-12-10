using System.Text.Json;

namespace Mboard.Engine;

/// <summary>O que o teclado aprende com quem digita: palavras novas e pares de palavras
/// seguidas, usados para prever a próxima palavra. Fica só no computador.</summary>
public sealed class UserModel
{
    /// <summary>Vezes que uma palavra fora do dicionário precisa ser usada para virar conhecida.</summary>
    public const int LearnThreshold = 2;

    private readonly Dictionary<string, int> _words = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, int>> _next = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, int> Words => _words;

    /// <summary>Disparado quando uma palavra passa a ser conhecida (forma escrita).</summary>
    public event Action<string>? WordKnown;

    private readonly Dictionary<string, string> _forms = new(StringComparer.Ordinal);

    /// <summary>Palavras conhecidas, na forma em que foram escritas.</summary>
    public IEnumerable<string> KnownWords =>
        _words.Where(kv => kv.Value >= LearnThreshold).Select(kv => _forms.GetValueOrDefault(kv.Key, kv.Key));

    private void Bump(string word, int newCount)
    {
        string w = Key(word);
        int old = _words.GetValueOrDefault(w);
        _words[w] = newCount;
        // Guarda a forma com maiúscula só se ela vier assim sempre (nome próprio).
        if (!_forms.ContainsKey(w) || word == w) _forms[w] = old == 0 || _forms.GetValueOrDefault(w) == word ? word : w;
        if (old < LearnThreshold && newCount >= LearnThreshold) WordKnown?.Invoke(_forms[w]);
    }

    private static string Key(string w) => w.ToLowerInvariant();

    /// <summary>Registra que <paramref name="word"/> foi escrita depois de <paramref name="previous"/>.</summary>
    public void Learn(string? previous, string word)
    {
        if (string.IsNullOrWhiteSpace(word)) return;
        string w = Key(word);
        Bump(word, _words.GetValueOrDefault(w) + 1);
        if (!string.IsNullOrEmpty(previous))
        {
            string p = Key(previous);
            if (!_next.TryGetValue(p, out var d)) _next[p] = d = new Dictionary<string, int>(StringComparer.Ordinal);
            // Guarda a forma escrita (ex.: "Brasil"), não a minúscula.
            d[word] = d.GetValueOrDefault(word) + 1;
        }
    }

    /// <summary>Marca a palavra como conhecida de uma vez (ex.: quem desfez a autocorreção).</summary>
    public void Accept(string word)
    {
        string w = Key(word);
        Bump(word, Math.Max(_words.GetValueOrDefault(w), LearnThreshold));
    }

    public bool Knows(string word) => _words.GetValueOrDefault(Key(word)) >= LearnThreshold;

    public int Uses(string word) => _words.GetValueOrDefault(Key(word));

    public double NextBonus(string? previous, string word)
    {
        if (string.IsNullOrEmpty(previous) || !_next.TryGetValue(Key(previous), out var d)) return 0;
        int n = 0;
        foreach (var (k, v) in d) if (string.Equals(k, word, StringComparison.OrdinalIgnoreCase)) n += v;
        return n == 0 ? 0 : 1.5 * Math.Log(1 + n);
    }

    public IReadOnlyList<string> PredictNext(string? previous, int max)
    {
        if (string.IsNullOrEmpty(previous) || !_next.TryGetValue(Key(previous), out var d)) return Array.Empty<string>();
        return d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => kv.Key).Take(max).ToList();
    }

    private sealed record Snapshot(int Version, Dictionary<string, int> Words, Dictionary<string, Dictionary<string, int>> Next,
        Dictionary<string, string>? Forms = null);

    public void Save(Stream stream) =>
        JsonSerializer.Serialize(stream, new Snapshot(2, _words, _next, _forms));

    public static UserModel Load(Stream stream)
    {
        var m = new UserModel();
        var s = JsonSerializer.Deserialize<Snapshot>(stream);
        if (s is null) return m;
        foreach (var (k, v) in s.Words ?? new()) m._words[k] = v;
        foreach (var (k, v) in s.Forms ?? new()) m._forms[k] = v;
        foreach (var (k, v) in s.Next ?? new()) m._next[k] = new Dictionary<string, int>(v, StringComparer.Ordinal);
        return m;
    }
}
