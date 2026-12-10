namespace Mboard.Engine;

/// <summary>Comparação de versões das releases ("v0.2.15") com a versão em execução.</summary>
public static class VersionCheck
{
    public static Version? ParseTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        string t = tag.Trim().TrimStart('v', 'V');
        int dash = t.IndexOfAny(new[] { '-', '+' });
        if (dash >= 0) t = t[..dash];
        return Version.TryParse(t, out var v) ? Normalize(v) : null;
    }

    public static Version Normalize(Version v) =>
        new(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build));

    /// <summary>A release <paramref name="tag"/> é mais nova que <paramref name="current"/> e
    /// não foi a que a pessoa mandou pular?</summary>
    public static bool IsNewer(string? tag, Version current, string? skipped = null)
    {
        var v = ParseTag(tag);
        if (v is null) return false;
        if (skipped is not null && ParseTag(skipped) == v) return false;
        return v > Normalize(current);
    }
}
