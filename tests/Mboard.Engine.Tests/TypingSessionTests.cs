using Mboard.Engine;

namespace Mboard.Engine.Tests;

public class TypingSessionTests
{
    private sealed class Screen
    {
        public string Text = "";
        public readonly TypingSession S;
        public Screen(Lexicon lex, UserModel? u = null) => S = Fixtures.Session(lex, u);
        public Screen Do(EditOp op) { Text = Fixtures.Apply(Text, op); return this; }
        public Screen Type(string letters)
        {
            foreach (char c in letters)
            {
                if (c == ' ') Do(S.Space());
                else if (c is '.' or ',' or '?' or '!') Do(S.Punctuation(c));
                else Do(S.TypeLetter(c.ToString()));
            }
            return this;
        }
    }

    [Fact]
    public void Primeira_letra_sai_maiuscula_e_espaco_corrige_acento()
    {
        var s = new Screen(Fixtures.Pt).Type("voce sabe ");
        Assert.Equal("Você sabe ", s.Text);
    }

    [Fact]
    public void Apagar_logo_depois_da_correcao_volta_a_palavra_original()
    {
        var s = new Screen(Fixtures.Pt).Type("oi nao ");
        Assert.Equal("Oi não ", s.Text);
        s.Do(s.S.Backspace());
        Assert.Equal("Oi nao", s.Text);
        s.Type(" ");
        Assert.Equal("Oi nao ", s.Text); // não corrige de novo
    }

    [Fact]
    public void Ponto_gruda_e_a_frase_seguinte_comeca_maiuscula()
    {
        var s = new Screen(Fixtures.Pt).Type("oi. tudo bem?");
        Assert.Equal("Oi. Tudo bem?", s.Text);
    }

    [Fact]
    public void Dois_espacos_viram_ponto()
    {
        var s = new Screen(Fixtures.Pt).Type("oi  tudo");
        Assert.Equal("Oi. Tudo", s.Text);
    }

    [Fact]
    public void Deslize_poe_espaco_antes_da_palavra_seguinte()
    {
        var s = new Screen(Fixtures.Pt);
        s.Do(s.S.Swipe(Fixtures.IdealPath("obrigado")));
        Assert.Equal("Obrigado", s.Text);
        s.Do(s.S.Swipe(Fixtures.IdealPath("pessoal")));
        Assert.Equal("Obrigado pessoal", s.Text);
        s.Do(s.S.Punctuation('!'));
        Assert.Equal("Obrigado pessoal!", s.Text);
    }

    [Fact]
    public void Apagar_depois_do_deslize_tira_a_palavra_inteira()
    {
        var s = new Screen(Fixtures.Pt).Type("oi");
        s.Do(s.S.Swipe(Fixtures.IdealPath("pessoal")));
        Assert.Equal("Oi pessoal", s.Text);
        s.Do(s.S.Backspace());
        Assert.Equal("Oi ", s.Text);
    }

    [Fact]
    public void Escolher_alternativa_do_deslize_troca_a_palavra()
    {
        var s = new Screen(Fixtures.Pt);
        s.Do(s.S.Swipe(Fixtures.IdealPath("esta")));
        Assert.Equal("Está", s.Text);
        int i = s.S.Suggestions.ToList().FindIndex(x => x.Text == "Esta");
        Assert.True(i > 0, string.Join(",", s.S.Suggestions.Select(x => x.Text)));
        s.Do(s.S.Pick(i));
        Assert.Equal("Esta", s.Text);
        s.Type("x");
        Assert.Equal("Esta x", s.Text);
    }

    [Fact]
    public void Escolher_sugestao_completa_a_palavra()
    {
        var s = new Screen(Fixtures.Pt).Type("obrig");
        int i = s.S.Suggestions.ToList().FindIndex(x => x.Text == "Obrigado");
        Assert.True(i >= 0, string.Join(",", s.S.Suggestions.Select(x => x.Text)));
        s.Do(s.S.Pick(i));
        Assert.Equal("Obrigado", s.Text);
        s.Type(" a");
        Assert.Equal("Obrigado a", s.Text);
    }

    [Fact]
    public void Shift_travado_escreve_tudo_maiusculo()
    {
        var s = new Screen(Fixtures.Pt);
        s.S.Shift = ShiftState.Locked;
        s.Type("oi tudo");
        Assert.Equal("OI TUDO", s.Text);
    }

    [Fact]
    public void Enter_fecha_a_palavra_com_correcao()
    {
        var s = new Screen(Fixtures.En);
        s.Type("teh");
        s.Do(s.S.Enter());
        Assert.Equal("The\n", s.Text);
        s.Type("ok");
        Assert.Equal("The\nOk", s.Text);
    }

    [Fact]
    public void Previsao_aparece_depois_de_aprender()
    {
        var u = new UserModel();
        var s = new Screen(Fixtures.Pt, u).Type("bom dia. bom ");
        Assert.Equal("dia", s.S.Suggestions[0].Text);
        s.Do(s.S.Pick(0));
        Assert.Equal("Bom dia. Bom dia", s.Text);
    }

    [Fact]
    public void Reset_esquece_a_palavra_em_andamento()
    {
        var s = new Screen(Fixtures.Pt).Type("nao");
        s.S.Reset();
        s.Text = "";
        s.Type(" ");
        Assert.Equal(" ", s.Text);
    }
}
