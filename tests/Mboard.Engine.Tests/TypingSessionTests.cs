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

public class EspacoDepoisDeApagarTests
{
    private static (TypingSession S, Func<string> Text, Action<EditOp> Do) Nova()
    {
        var s = Fixtures.Session(Fixtures.Pt);
        string text = "";
        return (s, () => text, op => text = Fixtures.Apply(text, op));
    }

    [Fact]
    public void Apagar_o_espaco_e_deslizar_poe_o_espaco_de_volta()
    {
        var (s, text, act) = Nova();
        foreach (char c in "ele") act(s.TypeLetter(c.ToString()));
        act(s.Space());
        act(s.Backspace());
        Assert.Equal("Ele", text());
        act(s.Swipe(Fixtures.IdealPath("agora")));
        Assert.Equal("Ele agora", text());
    }

    [Fact]
    public void Apagar_letras_da_palavra_anterior_e_deslizar_separa_as_palavras()
    {
        var (s, text, act) = Nova();
        act(s.Swipe(Fixtures.IdealPath("usando")));
        act(s.Space());
        foreach (char c in "elex") act(s.TypeLetter(c.ToString()));
        act(s.Space());
        act(s.Backspace());
        act(s.Backspace());
        Assert.Equal("Usando ele", text());
        act(s.Swipe(Fixtures.IdealPath("agora")));
        Assert.Equal("Usando ele agora", text());
    }

    [Fact]
    public void Apagar_palavra_deslizada_e_deslizar_de_novo_mantem_um_espaco()
    {
        var (s, text, act) = Nova();
        act(s.Swipe(Fixtures.IdealPath("colocar")));
        act(s.Swipe(Fixtures.IdealPath("pessoal")));
        act(s.Backspace());
        act(s.Backspace());
        Assert.Equal("Colocar", text());
        act(s.Swipe(Fixtures.IdealPath("agora")));
        Assert.Equal("Colocar agora", text());
    }

    [Fact]
    public void Sugestao_depois_de_apagar_o_espaco_tambem_separa()
    {
        var (s, text, act) = Nova();
        foreach (char c in "bom") act(s.TypeLetter(c.ToString()));
        act(s.Space());
        act(s.Backspace());
        act(s.Swipe(Fixtures.IdealPath("dia")));
        Assert.Equal("Bom dia", text());
    }

    [Fact]
    public void Depois_de_apagar_ate_o_comeco_nao_poe_espaco_antes()
    {
        var (s, text, act) = Nova();
        foreach (char c in "oi") act(s.TypeLetter(c.ToString()));
        act(s.Backspace());
        act(s.Backspace());
        act(s.Swipe(Fixtures.IdealPath("agora")));
        Assert.Equal("Agora", text());
    }
}

public class PalavraAprendidaTests
{
    [Fact]
    public void Palavra_digitada_duas_vezes_passa_a_sair_no_deslize()
    {
        // Dicionário pequeno e próprio, para não alterar o compartilhado pelos outros testes.
        var lex = new Lexicon("pt-BR");
        foreach (var (w, n) in new[] { ("de", 1000000L), ("mesa", 50000L), ("mesma", 80000L), ("roda", 40000L) }) lex.Add(w, n);
        var model = new LanguageModel(lex, new UserModel());
        var s = new TypingSession(() => model);
        Assert.DoesNotContain("mboard", model.Decoder.Decode(Fixtures.IdealPath("mboard"), 4).Select(c => c.Word));

        string text = "";
        void Do(EditOp op) => text = Fixtures.Apply(text, op);
        for (int i = 0; i < 2; i++)
        {
            foreach (char c in "mboard") Do(s.TypeLetter(c.ToString()));
            Do(s.Space());
        }
        Assert.Equal("Mboard mboard ", text);
        Assert.Equal("mboard", model.Decoder.Decode(Fixtures.IdealPath("mboard"), 4, w => model.SwipeBonus(null, w))[0].Word);
        Do(s.Swipe(Fixtures.IdealPath("mboard")));
        Assert.Equal("Mboard mboard mboard", text);
    }

    [Fact]
    public void Aprendizado_salvo_volta_ao_dicionario_ao_carregar()
    {
        var u = new UserModel();
        u.Accept("Zordon");
        var ms = new MemoryStream();
        u.Save(ms);
        ms.Position = 0;
        var lex = new Lexicon("pt-BR");
        lex.Add("de", 1000);
        var model = new LanguageModel(lex, UserModel.Load(ms));
        Assert.True(lex.Contains("zordon"));
        Assert.Equal("Zordon", lex.Get("zordon")!.Word);
    }
}

public class ContextoDaJanelaTests
{
    private static (TypingSession S, Func<string> Text, Action<EditOp> Do) Em(string inicial)
    {
        var s = Fixtures.Session(Fixtures.Pt);
        string text = inicial;
        s.SyncContext(text);
        return (s, () => text, op => text = Fixtures.Apply(text, op));
    }

    [Fact]
    public void Deslize_depois_de_texto_existente_poe_espaco()
    {
        var (s, text, act) = Em("Estou usando ele");
        act(s.Swipe(Fixtures.IdealPath("agora")));
        Assert.Equal("Estou usando ele agora", text());
    }

    [Fact]
    public void Depois_de_ponto_comeca_maiuscula_e_no_meio_da_frase_nao()
    {
        var (s, text, act) = Em("Tudo certo. ");
        act(s.TypeLetter("o"));
        Assert.Equal("Tudo certo. O", text());
        var (s2, text2, act2) = Em("tudo certo ");
        act2(s2.TypeLetter("o"));
        Assert.Equal("tudo certo o", text2());
    }

    [Fact]
    public void Campo_vazio_comeca_maiusculo_sem_espaco()
    {
        var (s, text, act) = Em("");
        act(s.Swipe(Fixtures.IdealPath("obrigado")));
        Assert.Equal("Obrigado", text());
    }

    [Fact]
    public void Cursor_no_fim_de_uma_palavra_continua_a_palavra()
    {
        var (s, text, act) = Em("vamos ao trab");
        foreach (char c in "alho") act(s.TypeLetter(c.ToString()));
        Assert.Equal("trabalho", s.CurrentWord);
        act(s.Space());
        Assert.Equal("vamos ao trabalho ", text());
    }

    [Fact]
    public void Texto_que_bate_com_o_escrito_nao_perde_o_espaco_pendente()
    {
        var s = Fixtures.Session(Fixtures.Pt);
        string text = "";
        text = Fixtures.Apply(text, s.Swipe(Fixtures.IdealPath("obrigado")));
        s.SyncContext(text);
        text = Fixtures.Apply(text, s.Backspace());
        Assert.Equal("", text); // apagou a palavra deslizada inteira
    }

    [Fact]
    public void Previsao_usa_a_palavra_antes_do_cursor()
    {
        var u = new UserModel();
        u.Learn("bom", "dia");
        var s = Fixtures.Session(Fixtures.Pt, u);
        s.SyncContext("Oi, bom ");
        Assert.Equal("dia", s.Suggestions[0].Text);
    }
}
