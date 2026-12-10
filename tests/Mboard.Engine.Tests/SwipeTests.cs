using Mboard.Engine;
using Xunit.Abstractions;

namespace Mboard.Engine.Tests;

public class SwipeTests
{
    private readonly ITestOutputHelper _out;
    public SwipeTests(ITestOutputHelper output) => _out = output;

    private static readonly SwipeDecoder PtDec = new(Fixtures.Pt, Fixtures.Layout);
    private static readonly SwipeDecoder EnDec = new(Fixtures.En, Fixtures.Layout);

    [Theory]
    [InlineData("obrigado")]
    [InlineData("trabalho")]
    [InlineData("amanhã")]
    [InlineData("coração")]
    [InlineData("pessoal")]
    [InlineData("telefone")]
    public void Traco_ideal_reconhece_a_palavra_em_portugues(string word)
    {
        var c = PtDec.Decode(Fixtures.IdealPath(word));
        Assert.NotEmpty(c);
        Assert.Equal(word, c[0].Word);
    }

    [Theory]
    [InlineData("keyboard")]
    [InlineData("hello")]
    [InlineData("windows")]
    [InlineData("because")]
    [InlineData("don't")]
    public void Traco_ideal_reconhece_a_palavra_em_ingles(string word)
    {
        var c = EnDec.Decode(Fixtures.IdealPath(word));
        Assert.NotEmpty(c);
        Assert.Equal(word, c[0].Word);
    }

    [Fact]
    public void Palavra_de_desenho_parecido_aparece_entre_as_alternativas()
    {
        // "teclado" e "telhado" passam pelas mesmas teclas em ordem quase igual;
        // a mais comum vence, a outra tem de aparecer para a pessoa escolher.
        var c = PtDec.Decode(Fixtures.IdealPath("teclado"), 4).Select(x => x.Word).ToList();
        Assert.Contains("teclado", c);
    }

    [Fact]
    public void Toque_curto_nao_e_deslize()
    {
        var c = PtDec.Decode(new[] { new PointD(1, 1.5), new PointD(1.2, 1.5) });
        Assert.Empty(c);
    }

    [Fact]
    public void Palavra_com_acento_ganha_da_sem_acento_quando_e_mais_comum()
    {
        // "e" e "é" têm o mesmo desenho; "você" é escrito sem acento no traço.
        var c = PtDec.Decode(Fixtures.IdealPath("voce"));
        Assert.Equal("você", c[0].Word);
    }

    [Fact]
    public void Bonus_do_usuario_desempata()
    {
        var path = Fixtures.IdealPath("esta");
        var semBonus = PtDec.Decode(path, 2);
        Assert.Equal("está", semBonus[0].Word);
        var comBonus = PtDec.Decode(path, 2, w => w == "esta" ? 5 : 0);
        Assert.Equal("esta", comBonus[0].Word);
    }

    /// <summary>Mede o acerto com traços sintéticos imitando a mão nas palavras mais
    /// comuns. É uma medida de regressão, não de qualidade real: traço de gente é outro.</summary>
    [Theory]
    [InlineData("pt-BR", 0.86, 0.95)]
    [InlineData("en", 0.86, 0.95)]
    public void Acerto_com_tracos_sinteticos(string lang, double minTop1, double minTop3)
    {
        var lex = lang == "en" ? Fixtures.En : Fixtures.Pt;
        var dec = lang == "en" ? EnDec : PtDec;
        var rng = new Random(42);
        var words = lex.Entries.Where(e => e.KeyPath.Length >= 3).Take(1500)
            .Where((_, i) => i % 5 == 0).ToList();
        int top1 = 0, top3 = 0;
        var misses = new List<string>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var e in words)
        {
            var c = dec.Decode(Fixtures.HumanPath(e.Word, rng), 3);
            // Palavras de mesmo desenho contam como acerto se a mais comum delas saiu.
            bool same(SwipeCandidate x) => x.Word == e.Word || (x.Word != e.Word && TextUtil.KeyPath(x.Word) == e.KeyPath && (lex.Get(x.Word)?.Count ?? 0) >= e.Count);
            if (c.Count > 0 && same(c[0])) top1++;
            else misses.Add($"{e.Word}->{(c.Count > 0 ? c[0].Word : "?")}");
            if (c.Any(same)) top3++;
        }
        sw.Stop();
        double r1 = top1 / (double)words.Count, r3 = top3 / (double)words.Count;
        _out.WriteLine($"{lang}: {words.Count} palavras, top1 {r1:P1}, top3 {r3:P1}, {sw.ElapsedMilliseconds / (double)words.Count:F1} ms/traço");
        _out.WriteLine("erros: " + string.Join(", ", misses.Take(40)));
        Assert.True(r1 >= minTop1, $"top1 {r1:P1}");
        Assert.True(r3 >= minTop3, $"top3 {r3:P1}");
    }
}
