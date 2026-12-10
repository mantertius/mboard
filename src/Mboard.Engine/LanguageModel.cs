namespace Mboard.Engine;

/// <summary>Tudo de um idioma: dicionário, deslize, sugestões e o que foi aprendido nele.
/// Palavra que a pessoa passa a usar entra no dicionário e já sai no deslize.</summary>
public sealed class LanguageModel
{
    /// <summary>Frequência dada a uma palavra aprendida: fica no meio do dicionário, alta o
    /// bastante para ganhar de palavras raras com desenho parecido.</summary>
    public const long LearnedCount = 3000;

    public string Language { get; }
    public Lexicon Lexicon { get; }
    public UserModel User { get; }
    public SwipeDecoder Decoder { get; }
    public Suggester Suggester { get; }

    public LanguageModel(Lexicon lexicon, UserModel user, KeyboardLayout? layout = null)
    {
        layout ??= KeyboardLayout.Qwerty;
        Language = lexicon.Language;
        Lexicon = lexicon;
        User = user;
        Decoder = new SwipeDecoder(lexicon, layout);
        Suggester = new Suggester(lexicon, layout, user);
        foreach (var w in user.KnownWords) Learn(w);
        user.WordKnown += Learn;
    }

    private void Learn(string word)
    {
        if (TextUtil.KeyPath(word).Length == 0) return;
        if (Lexicon.Get(word) is { } e && e.Count >= LearnedCount) return;
        Lexicon.Add(word, LearnedCount);
    }

    /// <summary>Bônus do deslize: palavra que a pessoa usa e a que costuma vir depois da anterior.</summary>
    public double SwipeBonus(string? previous, string word)
    {
        int uses = User.Uses(word);
        double b = User.NextBonus(previous, word) + (uses > 0 ? 0.6 * Math.Log(1 + uses) : 0);
        return Math.Min(b, SwipeDecoder.MaxBonus);
    }
}
