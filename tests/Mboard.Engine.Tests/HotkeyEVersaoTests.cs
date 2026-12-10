using Mboard.Engine;

namespace Mboard.Engine.Tests;

public class HotkeyEVersaoTests
{
    [Theory]
    [InlineData("Ctrl+Alt+K", true, true, false, false, 0x4Bu)]
    [InlineData(" win + shift + f9 ", false, false, true, true, 0x78u)]
    [InlineData("F8", false, false, false, false, 0x77u)]
    [InlineData("Ctrl+Espaço", true, false, false, false, 0x20u)]
    public void Atalho_valido(string text, bool ctrl, bool alt, bool shift, bool win, uint vk)
    {
        Assert.True(HotkeyText.TryParse(text, out var h));
        Assert.Equal((ctrl, alt, shift, win, vk), (h.Ctrl, h.Alt, h.Shift, h.Win, h.VirtualKey));
    }

    [Theory]
    [InlineData("")]
    [InlineData("K")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+K+J")]
    [InlineData("Ctrl+Seta")]
    public void Atalho_invalido(string text) => Assert.False(HotkeyText.TryParse(text, out _));

    [Theory]
    [InlineData("v0.2.15", "0.2.14", true)]
    [InlineData("v0.2.15", "0.2.15", false)]
    [InlineData("v0.3.1", "0.2.99", true)]
    [InlineData("0.2.15", "0.2.15.0", false)]
    [InlineData("lixo", "0.1.0", false)]
    public void Versao_nova(string tag, string atual, bool nova) =>
        Assert.Equal(nova, VersionCheck.IsNewer(tag, Version.Parse(atual)));

    [Fact]
    public void Versao_pulada_nao_avisa() =>
        Assert.False(VersionCheck.IsNewer("v0.2.20", new Version(0, 2, 1), skipped: "v0.2.20"));
}
