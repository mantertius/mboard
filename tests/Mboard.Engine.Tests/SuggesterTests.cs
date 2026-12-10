using Mboard.Engine;

namespace Mboard.Engine.Tests;

public class SuggesterTests
{
    private static Suggester Pt(UserModel? u = null) => new(Fixtures.Pt, Fixtures.Layout, u ?? new UserModel());
    private static Suggester En(UserModel? u = null) => new(Fixtures.En, Fixtures.Layout, u ?? new UserModel());

    [Theory]
    [InlineData("nao", "não")]
    [InlineData("voce", "você")]
    [InlineData("coracao", "coração")]
    [InlineData("Voce", "Você")]
    [InlineData("tambem", "também")]
    public void Repoe_acento_em_portugues(string typed, string expected) =>
        Assert.Equal(expected, Pt().AutocorrectFor(typed, null));

    [Theory]
    [InlineData("teh", "the")]
    [InlineData("becuase", "because")]
    [InlineData("dont", "don't")]
    [InlineData("hwllo", "hello")]
    public void Corrige_erro_de_digitacao_em_ingles(string typed, string expected) =>
        Assert.Equal(expected, En().AutocorrectFor(typed, null));

    [Theory]
    [InlineData("qyero", "quero")]
    [InlineData("obrugado", "obrigado")]
    public void Corrige_tecla_vizinha_em_portugues(string typed, string expected) =>
        Assert.Equal(expected, Pt().AutocorrectFor(typed, null));

    [Theory]
    [InlineData("esta")]
    [InlineData("casa")]
    [InlineData("e")]
    public void Nao_corrige_palavra_que_existe(string typed) =>
        Assert.Null(Pt().AutocorrectFor(typed, null));

    [Fact]
    public void Nao_corrige_palavra_que_o_usuario_ja_usa()
    {
        var u = new UserModel();
        u.Accept("zordon");
        Assert.Null(Pt(u).AutocorrectFor("zordon", null));
    }

    [Fact]
    public void Nao_corrige_quando_tem_numero()
    {
        Assert.Null(En().AutocorrectFor("h3llo", null));
    }

    [Fact]
    public void Sugestoes_trazem_a_correcao_primeiro_e_o_literal_depois()
    {
        var s = Pt().ForWord("nao", null);
        Assert.Equal("não", s[0].Text);
        Assert.True(s[0].IsAutocorrect);
        Assert.Equal("nao", s[1].Text);
        Assert.Equal(SuggestionKind.Literal, s[1].Kind);
    }

    [Fact]
    public void Sugestoes_completam_a_palavra()
    {
        var s = Pt().ForWord("obrig", null).Select(x => x.Text).ToList();
        Assert.Contains("obrigado", s);
    }

    [Fact]
    public void Previsao_usa_o_que_o_usuario_escreveu()
    {
        var u = new UserModel();
        u.Learn("bom", "dia");
        Assert.Equal("dia", Pt(u).NextWords("bom")[0].Text);
    }

    [Fact]
    public void Distancia_de_tecla_vizinha_custa_menos()
    {
        var s = En();
        Assert.True(s.EditCost("qyero", "quero") < s.EditCost("qpero", "quero"));
        Assert.Equal(0, s.EditCost("abc", "abc"));
    }

    [Fact]
    public void Sugestao_e_rapida()
    {
        var s = Pt();
        s.ForWord("a", null); // aquece índices
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var w in new[] { "obrugado", "coracao", "qyero", "a", "pr", "trabalhando" })
            s.ForWord(w, null);
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 600, $"6 palavras levaram {sw.ElapsedMilliseconds} ms");
    }
}
