using Mboard.Engine;

namespace Mboard.Engine.Tests;

public class BasicsTests
{
    [Theory]
    [InlineData("Você", "voce")]
    [InlineData("coração", "coracao")]
    [InlineData("don't", "dont")]
    [InlineData("I'm", "im")]
    public void Base_tira_acento_apostrofo_e_maiuscula(string word, string expected) =>
        Assert.Equal(expected, TextUtil.Base(word));

    [Theory]
    [InlineData("hello", "helo")]
    [InlineData("coração", "coracao")]
    [InlineData("isso", "iso")]
    public void KeyPath_junta_letras_repetidas(string word, string expected) =>
        Assert.Equal(expected, TextUtil.KeyPath(word));

    [Theory]
    [InlineData("Teh", "the", "The")]
    [InlineData("TEH", "the", "THE")]
    [InlineData("teh", "the", "the")]
    public void MatchCase_copia_o_padrao(string model, string word, string expected) =>
        Assert.Equal(expected, TextUtil.MatchCase(model, word));

    [Fact]
    public void Resample_devolve_pontos_equidistantes()
    {
        var pts = Geometry.Resample(new[] { new PointD(0, 0), new PointD(10, 0) }, 11);
        for (int i = 0; i < 11; i++) Assert.Equal(i, pts[i].X, 6);
    }

    [Fact]
    public void Resample_de_ponto_unico_repete_o_ponto()
    {
        var pts = Geometry.Resample(new[] { new PointD(3, 1) }, 5);
        Assert.All(pts, p => Assert.Equal(new PointD(3, 1), p));
    }

    [Fact]
    public void Layout_qwerty_tem_26_letras_e_centros_esperados()
    {
        var l = KeyboardLayout.Qwerty;
        Assert.Equal(26, l.Keys.Count);
        Assert.Equal(new PointD(0.5, 0.5), l.Find('q')!.Center);
        Assert.Equal(new PointD(1.0, 1.5), l.Find('a')!.Center);
        Assert.Equal(new PointD(2.0, 2.5), l.Find('z')!.Center);
        Assert.True(l.AreNeighbors('a', 's'));
        Assert.False(l.AreNeighbors('a', 'p'));
    }

    [Fact]
    public void Dicionarios_embutidos_carregam()
    {
        Assert.True(Fixtures.Pt.Entries.Count > 40000);
        Assert.True(Fixtures.En.Entries.Count > 40000);
        Assert.True(Fixtures.Pt.Contains("não"));
        Assert.True(Fixtures.Pt.Contains("coração"));
        Assert.True(Fixtures.En.Contains("don't"));
        Assert.NotNull(Fixtures.En.Get("i"));
        Assert.Equal("I", Fixtures.En.Get("i")!.Word);
    }

    [Fact]
    public void Prefixo_ignora_acento()
    {
        var words = Fixtures.Pt.WithPrefix("cora").Select(e => e.Word).ToList();
        Assert.Contains("coração", words);
    }

    [Fact]
    public void Modelo_do_usuario_salva_e_carrega()
    {
        var m = new UserModel();
        m.Learn("bom", "dia");
        m.Learn("bom", "dia");
        m.Learn("bom", "trabalho");
        var ms = new MemoryStream();
        m.Save(ms);
        ms.Position = 0;
        var back = UserModel.Load(ms);
        Assert.Equal(new[] { "dia", "trabalho" }, back.PredictNext("Bom", 3));
        Assert.True(back.Knows("dia"));
        Assert.False(back.Knows("trabalho"));
    }

    [Fact]
    public void EditOp_soma_consome_o_que_acabou_de_escrever()
    {
        var op = new EditOp(0, "abc") + new EditOp(2, "x");
        Assert.Equal(new EditOp(0, "ax"), op);
        var op2 = new EditOp(1, "a") + new EditOp(3, "");
        Assert.Equal(new EditOp(3, ""), op2);
    }
}
