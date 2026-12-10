namespace Mboard.Engine;

/// <summary>O que o app precisa mandar para a janela em foco: apagar N caracteres,
/// escrever um texto e, se for o caso, apertar Enter.</summary>
public readonly record struct EditOp(int Backspaces, string Text, bool PressEnter = false)
{
    public static EditOp None { get; } = new(0, "");
    public bool IsEmpty => Backspaces == 0 && Text.Length == 0 && !PressEnter;

    public static EditOp operator +(EditOp a, EditOp b)
    {
        if (a.PressEnter && !b.IsEmpty) throw new InvalidOperationException("Enter só pode ser o último passo.");
        // Apagar depois de escrever: consome o que acabou de ser escrito.
        string text = a.Text;
        int back = a.Backspaces;
        int eat = Math.Min(b.Backspaces, text.Length);
        text = text[..^eat];
        back += b.Backspaces - eat;
        return new EditOp(back, text + b.Text, b.PressEnter);
    }
}

public enum ShiftState { Off, Once, Locked }

/// <summary>Máquina de estados da digitação. Não conhece a janela de destino: só sabe o
/// que ela mesma escreveu, por isso o app chama <see cref="Reset"/> quando o foco muda.</summary>
public sealed class TypingSession
{
    private readonly Func<SwipeDecoder> _decoder;
    private readonly Func<Suggester> _suggester;
    private readonly UserModel _user;

    private string _word = "";
    private bool _pendingSpace;
    private bool _suppressAutocorrect;
    private string? _previous;
    private bool _lastWasSpaceAfterWord;
    private (string Original, string Corrected)? _lastCorrection;

    public ShiftState Shift { get; set; }
    public bool SentenceStart { get; private set; } = true;
    public bool AutoCorrect { get; set; } = true;
    public bool AutoCapitalize { get; set; } = true;
    public bool DoubleSpacePeriod { get; set; } = true;

    public string CurrentWord => _word;
    public IReadOnlyList<Suggestion> Suggestions { get; private set; } = Array.Empty<Suggestion>();

    /// <summary>Recebe fábricas para que a troca de idioma valha na hora.</summary>
    public TypingSession(Func<SwipeDecoder> decoder, Func<Suggester> suggester, UserModel user)
    {
        _decoder = decoder;
        _suggester = suggester;
        _user = user;
    }

    /// <summary>Maiúscula deve valer para a próxima letra?</summary>
    public bool UpperNext => Shift != ShiftState.Off || (AutoCapitalize && SentenceStart && _word.Length == 0);

    public void Reset()
    {
        _word = "";
        _pendingSpace = false;
        _suppressAutocorrect = false;
        _previous = null;
        _lastWasSpaceAfterWord = false;
        _lastCorrection = null;
        SentenceStart = true;
        Suggestions = Array.Empty<Suggestion>();
    }

    private string CaseFor(string text)
    {
        if (Shift == ShiftState.Locked) return text.ToUpperInvariant();
        if (UpperNext) return TextUtil.Capitalize(text);
        return text;
    }

    private void ConsumeShift()
    {
        if (Shift == ShiftState.Once) Shift = ShiftState.Off;
    }

    private void Commit(string word)
    {
        if (word.Length == 0) return;
        _user.Learn(_previous, word);
        _previous = word;
        _word = "";
        _suppressAutocorrect = false;
    }

    /// <summary>Fecha a palavra digitada tecla a tecla, aplicando a autocorreção.</summary>
    private EditOp FinishWord(string trailing)
    {
        string final = _word;
        var op = EditOp.None;
        _lastCorrection = null;
        if (!_pendingSpace && AutoCorrect && !_suppressAutocorrect)
        {
            string? fix = _suggester().AutocorrectFor(_word, _previous);
            if (fix is not null && fix != _word)
            {
                op = new EditOp(_word.Length, fix);
                _lastCorrection = (_word, fix);
                final = fix;
            }
        }
        Commit(final);
        _pendingSpace = false;
        return op + new EditOp(0, trailing);
    }

    public EditOp TypeLetter(string letter)
    {
        var op = EditOp.None;
        if (_pendingSpace)
        {
            Commit(_word);
            op += new EditOp(0, " ");
            _pendingSpace = false;
        }
        string cased = Shift == ShiftState.Locked ? letter.ToUpperInvariant() : UpperNext ? letter.ToUpperInvariant() : letter;
        ConsumeShift();
        SentenceStart = false;
        _word += cased;
        _lastWasSpaceAfterWord = false;
        _lastCorrection = null;
        Suggestions = _suggester().ForWord(_word, _previous);
        return op + new EditOp(0, cased);
    }

    public EditOp Space()
    {
        EditOp op;
        if (_word.Length > 0)
        {
            op = FinishWord(" ");
            _lastWasSpaceAfterWord = true;
        }
        else if (_lastWasSpaceAfterWord && DoubleSpacePeriod)
        {
            op = new EditOp(1, ". ");
            _lastWasSpaceAfterWord = false;
            _lastCorrection = null;
            SentenceStart = true;
        }
        else
        {
            op = new EditOp(0, " ");
            _pendingSpace = false;
            _lastWasSpaceAfterWord = false;
            _lastCorrection = null;
        }
        Suggestions = _suggester().NextWords(_previous);
        return op;
    }

    public EditOp Backspace()
    {
        _lastWasSpaceAfterWord = false;
        if (_lastCorrection is { } lc)
        {
            // Logo depois da autocorreção, apagar volta à palavra original.
            _lastCorrection = null;
            _user.Accept(lc.Original);
            _word = lc.Original;
            _previous = null;
            _suppressAutocorrect = true;
            Suggestions = _suggester().ForWord(_word, _previous);
            return new EditOp(lc.Corrected.Length + 1, lc.Original);
        }
        if (_pendingSpace && _word.Length > 0)
        {
            // Palavra que veio de deslize ou de sugestão sai inteira.
            int n = _word.Length;
            _word = "";
            _pendingSpace = false;
            Suggestions = _suggester().NextWords(_previous);
            return new EditOp(n, "");
        }
        _pendingSpace = false;
        if (_word.Length > 0)
        {
            _word = _word[..^1];
            Suggestions = _word.Length > 0 ? _suggester().ForWord(_word, _previous) : _suggester().NextWords(_previous);
            return new EditOp(1, "");
        }
        Suggestions = Array.Empty<Suggestion>();
        return new EditOp(1, "");
    }

    /// <summary>Deslize sobre as letras, em unidades de tecla.</summary>
    public EditOp Swipe(IReadOnlyList<PointD> path)
    {
        var cands = _decoder().Decode(path, 4, w => _user.NextBonus(_previous, w));
        if (cands.Count == 0) return EditOp.None;

        var op = EditOp.None;
        if (_word.Length > 0)
        {
            op += _pendingSpace ? Pass(() => Commit(_word)) : FinishWord("");
            op += new EditOp(0, " ");
        }
        else if (_pendingSpace)
        {
            op += new EditOp(0, " ");
        }

        string word = CaseFor(cands[0].Word);
        ConsumeShift();
        SentenceStart = false;
        _word = word;
        _pendingSpace = true;
        _lastWasSpaceAfterWord = false;
        _lastCorrection = null;
        Suggestions = cands.Select((c, i) => new Suggestion(TextUtil.MatchCase(word, c.Word),
            i == 0 ? SuggestionKind.Literal : SuggestionKind.SwipeAlternative)).ToList();
        return op + new EditOp(0, word);
    }

    private static EditOp Pass(Action a) { a(); return EditOp.None; }

    /// <summary>Troca a palavra em andamento pela sugestão escolhida (ou escreve a previsão).</summary>
    public EditOp Pick(int index)
    {
        if (index < 0 || index >= Suggestions.Count) return EditOp.None;
        var s = Suggestions[index];
        _lastWasSpaceAfterWord = false;
        _lastCorrection = null;

        if (_word.Length > 0)
        {
            string text = s.Kind == SuggestionKind.Literal ? s.Text : TextUtil.MatchCase(_word, s.Text);
            if (s.Kind == SuggestionKind.Literal && !_pendingSpace) _user.Accept(text);
            var op = new EditOp(_word.Length, text);
            _word = text;
            _pendingSpace = true;
            Suggestions = _suggester().NextWords(text);
            return op;
        }

        var lead = _pendingSpace ? new EditOp(0, " ") : EditOp.None;
        string w = CaseFor(s.Text);
        ConsumeShift();
        SentenceStart = false;
        _word = w;
        _pendingSpace = true;
        Suggestions = _suggester().NextWords(w);
        return lead + new EditOp(0, w);
    }

    /// <summary>Pontuação que gruda na palavra: . , ? ! ; :</summary>
    public EditOp Punctuation(char c)
    {
        var op = EditOp.None;
        if (_word.Length > 0) op = _pendingSpace ? Pass(() => Commit(_word)) : FinishWord("");
        _lastCorrection = null;
        _lastWasSpaceAfterWord = false;
        _pendingSpace = true;
        _word = "";
        SentenceStart = c is '.' or '?' or '!';
        Suggestions = Array.Empty<Suggestion>();
        return op + new EditOp(0, c.ToString());
    }

    /// <summary>Número ou símbolo solto (não entra na palavra).</summary>
    public EditOp Symbol(string s)
    {
        var op = EditOp.None;
        if (_word.Length > 0)
        {
            bool spaced = _pendingSpace;
            op = spaced ? Pass(() => Commit(_word)) : FinishWord("");
            _lastCorrection = null;
            if (spaced) op += new EditOp(0, " ");
        }
        else if (_pendingSpace && char.IsLetterOrDigit(s[0]))
        {
            op += new EditOp(0, " ");
        }
        _pendingSpace = false;
        _lastWasSpaceAfterWord = false;
        _word = "";
        SentenceStart = false;
        Suggestions = Array.Empty<Suggestion>();
        return op + new EditOp(0, s);
    }

    public EditOp Enter()
    {
        var op = _word.Length > 0 ? (_pendingSpace ? Pass(() => Commit(_word)) : FinishWord("")) : EditOp.None;
        _lastCorrection = null;
        _pendingSpace = false;
        _lastWasSpaceAfterWord = false;
        _previous = null;
        SentenceStart = true;
        Suggestions = Array.Empty<Suggestion>();
        return op + new EditOp(0, "", PressEnter: true);
    }
}
