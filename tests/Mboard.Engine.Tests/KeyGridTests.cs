using Mboard.Engine;

namespace Mboard.Engine.Tests;

public class KeyGridTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void Letras_desenhadas_batem_com_o_reconhecimento(bool extras, bool numeros)
    {
        var g = new KeyGrid(Layer.Letters, extras, numeros);
        foreach (var k in g.Keys.Where(k => k.Kind == KeyKind.Letter))
        {
            var center = g.ToLetterSpace(k.Rect.Center);
            var expected = KeyboardLayout.Qwerty.Find(k.Value[0])!.Center;
            Assert.Equal(expected.X, center.X, 9);
            Assert.Equal(expected.Y, center.Y, 9);
        }
        Assert.Equal(26, g.Keys.Count(k => k.Kind == KeyKind.Letter));
    }

    [Theory]
    [InlineData(Layer.Letters, true)]
    [InlineData(Layer.Symbols, true)]
    [InlineData(Layer.Letters, false)]
    [InlineData(Layer.Symbols, false)]
    public void Teclas_nao_se_sobrepoem_e_cabem_na_largura(Layer layer, bool extras)
    {
        foreach (bool numeros in new[] { false, true })
            SemSobreposicao(new KeyGrid(layer, extras, numeros));
    }

    private static void SemSobreposicao(KeyGrid g)
    {
        foreach (var a in g.Keys)
        {
            Assert.True(a.Rect.X >= 0 && a.Rect.X + a.Rect.W <= 10 + 1e-9, a.ToString());
            Assert.True(a.Rect.Y + a.Rect.H <= g.TotalHeight + 1e-9, a.ToString());
            foreach (var b in g.Keys)
            {
                if (ReferenceEquals(a, b)) continue;
                bool overlap = a.Rect.X < b.Rect.X + b.Rect.W - 1e-9 && b.Rect.X < a.Rect.X + a.Rect.W - 1e-9
                            && a.Rect.Y < b.Rect.Y + b.Rect.H - 1e-9 && b.Rect.Y < a.Rect.Y + a.Rect.H - 1e-9;
                Assert.False(overlap, $"{a} x {b}");
            }
        }
    }

    [Fact]
    public void Toque_acha_a_tecla()
    {
        var g = new KeyGrid(Layer.Letters, false);
        Assert.Equal("q", g.HitTest(new PointD(0.5, g.MainTop + 0.5))!.Value);
        Assert.Equal(KeyKind.Space, g.HitTest(new PointD(5, g.MainTop + 3.5))!.Kind);
        Assert.Equal(KeyKind.Suggestion, g.HitTest(new PointD(5, 0.3))!.Kind);
    }

    [Fact]
    public void Variantes_de_acento()
    {
        Assert.Contains("ã", KeyGrid.Variants('a'));
        Assert.Contains("ç", KeyGrid.Variants('C'));
        Assert.Empty(KeyGrid.Variants('k'));
    }
}
