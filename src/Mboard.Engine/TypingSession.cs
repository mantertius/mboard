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
    private readonly Func<UserModel> _userOf;
    private readonly Func<string?, string, double> _swipeBonus;
    private UserModel _user => _userOf();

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
        _userOf = () => user;
        _swipeBonus = user.NextBonus;
    }

    /// <summary>Sessão que segue o idioma ativo (cada idioma com o seu aprendizado).</summary>
    public TypingSession(Func<LanguageModel> model)
    {
        _decoder = () => model().Decoder;
        _suggester = () => model().Suggester;
        _userOf = () => model().User;
        _swipeBonus = (p, w) => model().SwipeBonus(p, w);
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
        _tail = "";
        _tailFromStart = false;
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

    private EditOp TypeLetterCore(string letter)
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

    private EditOp SpaceCore()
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

    private EditOp BackspaceCore()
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
    private EditOp SwipeCore(IReadOnlyList<PointD> path)
    {
        var cands = _decoder().Decode(path, 4, w => _swipeBonus(_previous, w));
        if (cands.Count == 0) return EditOp.None;

        var op = EditOp.None;
        if (_word.Length > 0)
        {
            op += _pendingSpace ? Pass(() => Commit(_word)) : FinishWord("");
            op += new EditOp(0, " ");
        }
        else if (_pendingSpace || NeedsLeadingSpace())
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


    // ------------------------------------------------------------ texto já escrito
    // O teclado não lê a janela de destino; guarda o fim do que ele mesmo escreveu,
    // para saber se precisa de espaço antes da próxima palavra e para retomar a
    // palavra anterior quando se apaga até ela.

    private const int TailMax = 200;
    private string _tail = "";
    private bool _tailFromStart = true;
    private bool _syncing;

    /// <summary>O fim do texto que o teclado escreveu desde o último <see cref="Reset"/>.</summary>
    public string KnownText => _tail;

    private EditOp Track(EditOp op)
    {
        if (op.Backspaces > _tail.Length)
        {
            _tail = "";
            _tailFromStart = false;
        }
        else
        {
            _tail = _tail[..^op.Backspaces];
        }
        _tail += op.Text;
        if (op.PressEnter) _tail += "\n";
        if (_tail.Length > TailMax)
        {
            _tail = _tail[^TailMax..];
            _tailFromStart = false;
        }
        return op;
    }

    private static bool Wordish(char c) => char.IsLetter(c) || c == '\'' || c == '\u2019';

    /// <summary>Palavra nova colada no texto anterior precisa de espaço antes?</summary>
    private bool NeedsLeadingSpace()
    {
        if (_tail.Length == 0) return false;
        char c = _tail[^1];
        return char.IsLetterOrDigit(c) || c is '.' or ',' or '!' or '?' or ';' or ':' or '%' or ')' or '"';
    }

    /// <summary>Depois de apagar até sair da palavra: retoma a palavra que ficou antes do
    /// cursor (sem autocorrigir de novo) e decide se a próxima letra começa frase.</summary>
    private void ResumeFromTail()
    {
        if (_word.Length > 0) return;
        int i = _tail.Length;
        while (i > 0 && Wordish(_tail[i - 1])) i--;
        _word = _tail[i..];
        _pendingSpace = false;
        _suppressAutocorrect = _word.Length > 0;
        if (_word.Length > 0 && !_syncing) _previous = null;
        string before = _tail[..i].TrimEnd(' ');
        SentenceStart = _word.Length == 0 &&
            (before.Length == 0 ? _tailFromStart : before[^1] is '.' or '!' or '?' or '\n');
        Suggestions = _word.Length > 0 ? _suggester().ForWord(_word, null) : _suggester().NextWords(_previous);
    }

    public EditOp TypeLetter(string letter) => Track(TypeLetterCore(letter));

    public EditOp Space() => Track(SpaceCore());

    public EditOp Backspace()
    {
        var op = Track(BackspaceCore());
        ResumeFromTail();
        return op;
    }

    public EditOp Swipe(IReadOnlyList<PointD> path) => Track(SwipeCore(path));

    public EditOp Pick(int index) => Track(PickCore(index));

    public EditOp Punctuation(char c) => Track(PunctuationCore(c));

    public EditOp Symbol(string s) => Track(SymbolCore(s));

    public EditOp Enter() => Track(EnterCore());

    /// <summary>Texto antes do cursor lido da janela de destino. Se não bate com o que o
    /// teclado acha que escreveu (a pessoa clicou em outro ponto, usou o teclado físico,
    /// trocou de campo), recomeça a partir dele: retoma a palavra sob o cursor, decide
    /// maiúscula e espaço pelo texto real e usa a palavra anterior para prever a próxima.</summary>
    public void SyncContext(string? before)
    {
        if (before is null) return;
        bool fromStart = before.Length <= TailMax;
        string b = fromStart ? before : before[^TailMax..];
        if (b == _tail || (_tail.Length > 0 && b.Length >= _tail.Length && b.EndsWith(_tail, StringComparison.Ordinal)))
        {
            _tail = b;
            _tailFromStart = fromStart;
            return;
        }
        _word = "";
        _pendingSpace = false;
        _lastCorrection = null;
        _lastWasSpaceAfterWord = b.EndsWith(' ') && b.Length > 1 && Wordish(b[^2]);
        _tail = b;
        _tailFromStart = fromStart;
        _previous = PreviousWordIn(b);
        _syncing = true;
        try { ResumeFromTail(); } finally { _syncing = false; }
    }

    private static string? PreviousWordIn(string text)
    {
        int i = text.Length;
        while (i > 0 && Wordish(text[i - 1])) i--;          // palavra sob o cursor
        int end = i;
        while (end > 0 && text[end - 1] == ' ') end--;
        if (end == i && i != text.Length) return null;      // cursor colado em pontuação
        if (end > 0 && !Wordish(text[end - 1])) return null; // pontuação antes: frase nova
        int start = end;
        while (start > 0 && Wordish(text[start - 1])) start--;
        return start < end ? text[start..end] : null;
    }

    private static EditOp Pass(Action a) { a(); return EditOp.None; }

    /// <summary>Troca a palavra em andamento pela sugestão escolhida (ou escreve a previsão).</summary>
    private EditOp PickCore(int index)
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

        var lead = _pendingSpace || NeedsLeadingSpace() ? new EditOp(0, " ") : EditOp.None;
        string w = CaseFor(s.Text);
        ConsumeShift();
        SentenceStart = false;
        _word = w;
        _pendingSpace = true;
        Suggestions = _suggester().NextWords(w);
        return lead + new EditOp(0, w);
    }

    /// <summary>Pontuação que gruda na palavra: . , ? ! ; :</summary>
    private EditOp PunctuationCore(char c)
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
    private EditOp SymbolCore(string s)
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

    private EditOp EnterCore()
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
