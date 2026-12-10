using System.Globalization;
using System.Text;

namespace Mboard.Engine;

public static class TextUtil
{
    /// <summary>Minúsculas, sem acento e sem apóstrofo: "Você" -> "voce", "don't" -> "dont".</summary>
    public static string Base(string word)
    {
        var sb = new StringBuilder(word.Length);
        foreach (char c in word.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (c == '\'' || c == '’') continue;
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>Sequência de teclas do deslize: só a-z, sem repetir letra seguida.</summary>
    public static string KeyPath(string word)
    {
        var b = Base(word);
        var sb = new StringBuilder(b.Length);
        foreach (char c in b)
        {
            if (c < 'a' || c > 'z') continue;
            if (sb.Length > 0 && sb[^1] == c) continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static bool IsAllUpper(string s)
    {
        int letters = 0;
        foreach (char c in s)
        {
            if (!char.IsLetter(c)) continue;
            letters++;
            if (!char.IsUpper(c)) return false;
        }
        return letters > 1;
    }

    public static string Capitalize(string s) =>
        s.Length == 0 ? s : char.ToUpper(s[0], CultureInfo.InvariantCulture) + s[1..];

    /// <summary>Copia o padrão de maiúsculas de <paramref name="model"/> para <paramref name="word"/>.</summary>
    public static string MatchCase(string model, string word)
    {
        if (model.Length == 0) return word;
        if (IsAllUpper(model)) return word.ToUpperInvariant();
        if (char.IsUpper(model[0])) return Capitalize(word);
        return word;
    }
}
