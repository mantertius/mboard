using Mboard.Engine;

namespace Mboard.Engine.Tests;

public class IdleStagesTests
{
    [Theory]
    [InlineData(0, IdleStage.Active)]
    [InlineData(5.9, IdleStage.Active)]
    [InlineData(6, IdleStage.Faded)]
    [InlineData(29, IdleStage.Faded)]
    [InlineData(30, IdleStage.Collapsed)]
    public void Fica_translucido_e_depois_recolhe(double s, IdleStage esperado) =>
        Assert.Equal(esperado, new IdleStages(true, 6, true, 30).At(s));

    [Fact]
    public void Recolher_desligado_para_no_translucido() =>
        Assert.Equal(IdleStage.Faded, new IdleStages(true, 6, false, 30).At(999));

    [Fact]
    public void Recolher_sem_translucido_vai_direto() =>
        Assert.Equal(IdleStage.Collapsed, new IdleStages(false, 6, true, 10).At(10));

    [Fact]
    public void Tempo_de_recolher_menor_que_o_de_translucido_espera_o_translucido()
    {
        var st = new IdleStages(true, 20, true, 5);
        Assert.Equal(IdleStage.Active, st.At(10));
        Assert.Equal(IdleStage.Collapsed, st.At(20));
    }

    [Fact]
    public void Proxima_mudanca()
    {
        var st = new IdleStages(true, 6, true, 30);
        Assert.Equal(6, st.NextChange(0));
        Assert.Equal(24, st.NextChange(6));
        Assert.Null(st.NextChange(30));
    }
}
