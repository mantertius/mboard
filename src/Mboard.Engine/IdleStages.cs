namespace Mboard.Engine;

public enum IdleStage { Active, Faded, Collapsed }

/// <summary>Estágios de inatividade do teclado: primeiro fica translúcido, depois recolhe
/// num botão. Os tempos contam a partir do último toque.</summary>
public sealed record IdleStages(bool Fade, double FadeSeconds, bool Collapse, double CollapseSeconds)
{
    public IdleStage At(double secondsIdle)
    {
        if (Collapse && secondsIdle >= CollapseAt) return IdleStage.Collapsed;
        if (Fade && secondsIdle >= FadeSeconds) return IdleStage.Faded;
        return IdleStage.Active;
    }

    /// <summary>Recolher nunca acontece antes de ficar translúcido.</summary>
    public double CollapseAt => Fade ? Math.Max(CollapseSeconds, FadeSeconds) : CollapseSeconds;

    /// <summary>Segundos até a próxima mudança de estágio, ou null se não há próxima.</summary>
    public double? NextChange(double secondsIdle) => At(secondsIdle) switch
    {
        IdleStage.Active when Fade && secondsIdle < FadeSeconds => FadeSeconds - secondsIdle,
        IdleStage.Active or IdleStage.Faded when Collapse => CollapseAt - secondsIdle,
        _ => null,
    };
}
