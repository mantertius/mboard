using System;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Mboard.App;

/// <summary>Lê, pela Automação da Interface do Windows, o texto antes do cursor no campo
/// em foco. Campo de senha nunca é lido. Quando o programa não expõe o texto, devolve
/// null e o teclado segue só com o que ele mesmo escreveu.</summary>
public static class ContextReader
{
    public const int MaxChars = 200;

    /// <summary>Começa a leitura fora da tela, para não travar o teclado.</summary>
    public static Task<string?> BeginRead() => Task.Run(ReadBeforeCaret);

    /// <summary>Espera a leitura até <paramref name="timeoutMs"/>; passou disso, desiste.</summary>
    public static string? Wait(Task<string?>? task, int timeoutMs = 120)
    {
        if (task is null) return null;
        try
        {
            return task.Wait(timeoutMs) ? task.Result : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? ReadBeforeCaret()
    {
        try
        {
            var el = AutomationElement.FocusedElement;
            if (el is null) return null;
            if (el.Current.IsPassword) return null;

            if (el.TryGetCurrentPattern(TextPattern.Pattern, out var tpObj) && tpObj is TextPattern tp)
            {
                var sel = tp.GetSelection();
                if (sel is null || sel.Length == 0) return null;
                var range = sel[0].Clone();
                // Do começo da seleção para trás.
                range.MoveEndpointByRange(TextPatternRangeEndpoint.End, range, TextPatternRangeEndpoint.Start);
                range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -MaxChars);
                return Normalize(range.GetText(MaxChars));
            }

            if (el.TryGetCurrentPattern(ValuePattern.Pattern, out var vpObj) && vpObj is ValuePattern vp)
            {
                if (vp.Current.IsReadOnly) return null;
                // Sem posição do cursor: supõe o fim do texto, o caso comum ao digitar.
                string v = vp.Current.Value ?? "";
                return Normalize(v.Length > MaxChars ? v[^MaxChars..] : v);
            }
        }
        catch (Exception)
        {
            // Programa que não responde, elemento que sumiu: segue sem contexto.
        }
        return null;
    }

    private static string Normalize(string s) => s.Replace("\r\n", "\n").Replace('\r', '\n').Replace(' ', ' ');
}
