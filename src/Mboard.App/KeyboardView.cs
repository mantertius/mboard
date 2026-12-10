using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Mboard.Engine;

namespace Mboard.App;

/// <summary>O teclado desenhado à mão: teclas, sugestões, rastro do deslize, prévia da
/// tecla e o balão de acentos. Recebe mouse, caneta e toque (o toque chega como mouse).</summary>
public sealed class KeyboardView : FrameworkElement
{
    private static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly EngineHost _engine;
    private readonly Settings _settings;
    private Theme _theme;
    private KeyGrid _grid;
    private Layer _layer = Layer.Letters;

    // Toque em andamento.
    private KeyDef? _pressed;
    private Point _pressPos;
    private readonly List<PointD> _path = new();
    private readonly List<Point> _trail = new();
    private bool _swiping;
    private bool _draggingWindow;
    private bool _layerSlide;
    private KeyDef? _hover;
    private Point _dragStart;
    private IReadOnlyList<string>? _popup;
    private KeyDef? _popupKey;
    private int _popupIndex;
    private Task<string?>? _context;
    private DateTime _lastOutput = DateTime.MinValue;

    private readonly DispatcherTimer _longPress = new();
    private readonly DispatcherTimer _repeat = new();
    private DateTime _lastShiftTap = DateTime.MinValue;
    private readonly Dictionary<string, (bool On, bool Locked, DateTime LastTap)> _mods = new()
    {
        ["ctrl"] = (false, false, DateTime.MinValue),
        ["alt"] = (false, false, DateTime.MinValue),
        ["win"] = (false, false, DateTime.MinValue),
    };

    public double KeyWidth => _settings.KeySize;
    public double KeyHeight => _settings.KeySize * _settings.KeyHeightRatio;

    public event Action? HideRequested;
    public event Action? MenuRequested;
    public event Action<double, double>? DragBy;
    public event Action? DragEnded;
    public event Action? LanguageChanged;
    /// <summary>Qualquer toque no teclado (para a transparência por inatividade).</summary>
    public event Action? Activity;

    public KeyboardView(EngineHost engine, Settings settings)
    {
        _engine = engine;
        _settings = settings;
        _theme = Theme.From(settings);
        _grid = new KeyGrid(_layer, settings.ShowExtras, settings.NumberRow);
        Focusable = false;
        Stylus.SetIsPressAndHoldEnabled(this, false);
        Stylus.SetIsFlicksEnabled(this, false);
        Stylus.SetIsTapFeedbackEnabled(this, false);
        _longPress.Tick += (_, _) => OnLongPress();
        _repeat.Tick += (_, _) => OnRepeat();
        ApplySettings();
    }

    /// <summary>Relê a personalização (tema, tamanho, linhas extras, digitação).</summary>
    public void ApplySettings()
    {
        _theme = Theme.From(_settings);
        _grid = new KeyGrid(_layer, _settings.ShowExtras, _settings.NumberRow);
        _longPress.Interval = TimeSpan.FromMilliseconds(Math.Clamp(_settings.LongPressMs, 150, 1500));
        var s = _engine.Session;
        s.AutoCorrect = _settings.AutoCorrect;
        s.AutoCapitalize = _settings.AutoCapitalize;
        s.DoubleSpacePeriod = _settings.DoubleSpacePeriod;
        Width = 10 * KeyWidth;
        Height = _grid.TotalHeight * KeyHeight;
        InvalidateVisual();
    }

    /// <summary>O foco foi para outra janela: o que o teclado sabia do texto não vale mais.</summary>
    public void ContextLost()
    {
        _engine.Session.Reset();
        InvalidateVisual();
    }

    private PointD ToUnits(Point p) => new(p.X / KeyWidth, p.Y / KeyHeight);

    private Rect ToPixels(RectD r) => new(r.X * KeyWidth, r.Y * KeyHeight, r.W * KeyWidth, r.H * KeyHeight);

    // ------------------------------------------------------------------ desenho

    protected override void OnRender(DrawingContext dc)
    {
        var t = _theme;
        double radius = _settings.KeyRadius, gap = _settings.KeyGap, fs = _settings.FontScale;
        dc.DrawRoundedRectangle(t.Background, null, new Rect(0, 0, ActualWidth, ActualHeight), radius + 2, radius + 2);
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var s = _engine.Session;
        bool upper = s.UpperNext;

        foreach (var k in _grid.Keys)
        {
            var r = ToPixels(k.Rect);
            var inner = new Rect(r.X + gap, r.Y + gap, Math.Max(0, r.Width - 2 * gap), Math.Max(0, r.Height - 2 * gap));
            switch (k.Kind)
            {
                case KeyKind.Suggestion:
                    DrawSuggestion(dc, k, inner, dip);
                    continue;
                case KeyKind.Grip:
                    DrawText(dc, "::", inner, t.Dim, Face, KeyHeight * 0.3 * fs, dip);
                    continue;
                case KeyKind.Menu:
                case KeyKind.Hide:
                    if (ReferenceEquals(k, _pressed)) dc.DrawRoundedRectangle(t.Pressed, null, inner, radius, radius);
                    DrawText(dc, k.Label, inner, t.Dim, Face, KeyHeight * 0.3 * fs, dip);
                    continue;
            }

            bool plain = k.Kind is KeyKind.Letter or KeyKind.Symbol or KeyKind.Space or KeyKind.Punctuation;
            Brush? fill = plain ? (_settings.KeyBorders ? t.Key : null) : t.Special;
            Brush text = t.Text;
            bool active = (k.Kind == KeyKind.Enter)
                          || (k.Kind == KeyKind.Shift && s.Shift != ShiftState.Off)
                          || (k.Kind == KeyKind.Modifier && _mods[k.Value].On);
            if (active) { fill = t.Accent; text = t.AccentText; }
            bool down = ReferenceEquals(k, _pressed) && !_swiping && !_layerSlide;
            if (down || (_layerSlide && ReferenceEquals(k, _hover))) fill = t.Pressed;
            if (fill is not null) dc.DrawRoundedRectangle(fill, null, inner, radius, radius);

            string label = k.Kind switch
            {
                KeyKind.Letter => upper ? k.Label.ToUpperInvariant() : k.Label,
                KeyKind.Language => _engine.Language == "pt-BR" ? "PT" : "EN",
                KeyKind.Space => _engine.Language == "pt-BR" ? "português" : "English",
                KeyKind.Shift => s.Shift == ShiftState.Locked ? "CAPS" : "Shift",
                _ => k.Label,
            };
            double size = (plain && k.Kind != KeyKind.Space ? KeyHeight * 0.38 : KeyHeight * 0.24) * fs;
            DrawText(dc, label, inner, k.Kind == KeyKind.Space ? t.Dim : text, Face, size, dip);
        }

        if (_settings.ShowTrail && _trail.Count > 1)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(_trail[0], false, false);
                g.PolyLineTo(_trail.Skip(1).ToList(), true, true);
            }
            var pen = new Pen(t.Trail, KeyWidth * 0.12) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, pen, geo);
        }

        // Prévia da tecla acima do dedo, como nos celulares.
        if (_settings.KeyPopup && _pressed is { } pk && !_swiping && _popup is null
            && pk.Kind is KeyKind.Letter or KeyKind.Symbol or KeyKind.Punctuation)
            DrawPreview(dc, pk, upper, dip);
        if (_layerSlide && _hover is { } hk && hk.Kind is KeyKind.Symbol or KeyKind.Punctuation)
            DrawPreview(dc, hk, false, dip);

        if (_popup is not null && _popupKey is not null) DrawPopup(dc, dip);
    }

    private void DrawPreview(DrawingContext dc, KeyDef k, bool upper, double dip)
    {
        var r = ToPixels(k.Rect);
        double h = KeyHeight * 1.1;
        var box = new Rect(r.X - KeyWidth * 0.1, Math.Max(0, r.Y - h - 2), r.Width + KeyWidth * 0.2, h);
        dc.DrawRoundedRectangle(_theme.Special, new Pen(_theme.Accent, 1), box, _settings.KeyRadius + 2, _settings.KeyRadius + 2);
        string label = k.Kind == KeyKind.Letter && upper ? k.Label.ToUpperInvariant() : k.Label;
        DrawText(dc, label, box, _theme.Text, Face, KeyHeight * 0.55 * _settings.FontScale, dip);
    }

    private void DrawSuggestion(DrawingContext dc, KeyDef k, Rect r, double dip)
    {
        // A sugestão principal fica no meio, como nos teclados de celular.
        int slot = int.Parse(k.Value, CultureInfo.InvariantCulture);
        int index = slot switch { 0 => 1, 1 => 0, _ => 2 };
        var list = _engine.Session.Suggestions;
        if (index >= list.Count) return;
        var sug = list[index];
        bool hasAuto = list.Any(x => x.IsAutocorrect);
        string text = sug.Kind == SuggestionKind.Literal && hasAuto ? $"\"{sug.Text}\"" : sug.Text;
        if (ReferenceEquals(k, _pressed)) dc.DrawRoundedRectangle(_theme.Pressed, null, r, _settings.KeyRadius, _settings.KeyRadius);
        DrawText(dc, text, r, _theme.Text, index == 0 ? Bold : Face, KeyHeight * 0.3 * _settings.FontScale, dip);
        if (slot < 2)
            dc.DrawRectangle(_theme.Special, null, new Rect(r.Right + 2, r.Y + r.Height * 0.25, 1, r.Height * 0.5));
    }

    private void DrawPopup(DrawingContext dc, double dip)
    {
        var box = PopupRect();
        double w = KeyWidth, h = KeyHeight;
        dc.DrawRoundedRectangle(_theme.Special, new Pen(_theme.Accent, 1), box, 8, 8);
        bool upper = _engine.Session.UpperNext;
        for (int i = 0; i < _popup!.Count; i++)
        {
            var cell = new Rect(box.X + i * w + 3, box.Y + 3, w - 6, h - 6);
            if (i == _popupIndex) dc.DrawRoundedRectangle(_theme.Accent, null, cell, 6, 6);
            string v = upper ? _popup[i].ToUpperInvariant() : _popup[i];
            DrawText(dc, v, cell, i == _popupIndex ? _theme.AccentText : _theme.Text, Face, h * 0.38 * _settings.FontScale, dip);
        }
    }

    private Rect PopupRect()
    {
        var kr = ToPixels(_popupKey!.Rect);
        double total = KeyWidth * _popup!.Count;
        double x = Math.Clamp(kr.X + kr.Width / 2 - total / 2, 0, Math.Max(0, ActualWidth - total));
        return new Rect(x, Math.Max(0, kr.Y - KeyHeight), total, KeyHeight);
    }

    private static void DrawText(DrawingContext dc, string text, Rect r, Brush brush, Typeface face, double size, double dip)
    {
        if (string.IsNullOrEmpty(text) || r.Width <= 0 || size <= 0) return;
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, dip)
        {
            MaxTextWidth = r.Width,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
        };
        dc.DrawText(ft, new Point(r.X, r.Y + (r.Height - ft.Height) / 2));
    }

    // ------------------------------------------------------------------ contexto

    /// <summary>Começa a ler o texto do campo em foco. Logo depois de o teclado escrever,
    /// o programa de destino pode ainda não ter processado as teclas; aí não lê.</summary>
    private void BeginContextRead()
    {
        _context = null;
        if (!_settings.ReadContext) return;
        if ((DateTime.UtcNow - _lastOutput).TotalMilliseconds < 350) return;
        _context = ContextReader.BeginRead();
    }

    private void SyncContext()
    {
        var task = _context;
        _context = null;
        if (task is null) return;
        string? text = ContextReader.Wait(task);
        if (text is not null) _engine.Session.SyncContext(text);
    }

    // ------------------------------------------------------------------ entrada

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Activity?.Invoke();
        if (e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(this);

        if (_draggingWindow)
        {
            DragBy?.Invoke(pos.X - _dragStart.X, pos.Y - _dragStart.Y);
            return;
        }

        if (_layerSlide)
        {
            var h = _grid.HitTest(ToUnits(pos));
            if (!ReferenceEquals(h, _hover)) { _hover = h; InvalidateVisual(); }
            return;
        }

        if (_popup is not null)
        {
            var pr = PopupRect();
            _popupIndex = pos.X < pr.X || pos.X > pr.Right ? -1 : Math.Clamp((int)((pos.X - pr.X) / KeyWidth), 0, _popup.Count - 1);
            InvalidateVisual();
            return;
        }

        if (_pressed?.Kind != KeyKind.Letter) return;
        if (!_swiping && _settings.GestureTyping && (pos - _pressPos).Length / KeyWidth > SwipeDecoder.MinSwipeLength)
        {
            _swiping = true;
            _longPress.Stop();
        }
        _path.Add(_grid.ToLetterSpace(ToUnits(pos)));
        _trail.Add(pos);
        if (_swiping) InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Activity?.Invoke();
        var pos = e.GetPosition(this);
        var key = _grid.HitTest(ToUnits(pos));
        _pressed = key;
        _pressPos = pos;
        _swiping = false;
        _layerSlide = false;
        _path.Clear();
        _trail.Clear();
        CaptureMouse();
        e.Handled = true;
        if (key is null) return;

        if (key.Kind is KeyKind.Letter or KeyKind.Symbol or KeyKind.Punctuation or KeyKind.Space
            or KeyKind.Enter or KeyKind.Suggestion or KeyKind.Backspace)
            BeginContextRead();

        switch (key.Kind)
        {
            case KeyKind.Grip:
                _draggingWindow = true;
                _dragStart = pos;
                break;
            case KeyKind.Letter:
                _path.Add(_grid.ToLetterSpace(ToUnits(pos)));
                _trail.Add(pos);
                if (KeyGrid.Variants(key.Value[0]).Count > 0) _longPress.Start();
                break;
            case KeyKind.Backspace:
                SyncContext();
                Apply(_engine.Session.Backspace());
                _repeat.Interval = TimeSpan.FromMilliseconds(450);
                _repeat.Start();
                break;
            case KeyKind.Layer:
                // Segurar ?123 e deslizar até um símbolo escreve o símbolo e volta às letras.
                SwitchLayer(_layer == Layer.Letters ? Layer.Symbols : Layer.Letters);
                _layerSlide = true;
                _hover = null;
                break;
        }
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(this);
        ReleaseMouseCapture();
        _longPress.Stop();
        _repeat.Stop();
        e.Handled = true;

        try
        {
            if (_draggingWindow)
            {
                _draggingWindow = false;
                DragEnded?.Invoke();
                return;
            }
            if (_layerSlide)
            {
                var target = _grid.HitTest(ToUnits(pos));
                if (target is not null && target.Kind is KeyKind.Symbol or KeyKind.Punctuation)
                {
                    BeginContextRead();
                    Tap(target);
                    SwitchLayer(Layer.Letters);
                }
                // Soltou no próprio ?123: fica na camada nova, como um toque normal.
                return;
            }
            if (_popup is not null)
            {
                if (_popupIndex >= 0)
                {
                    SyncContext();
                    Apply(_engine.Session.TypeLetter(_popup[_popupIndex]));
                }
                return;
            }
            if (_swiping)
            {
                if (AnyModifier()) { ClearOneShotModifiers(); return; }
                SyncContext();
                Apply(_engine.Session.Swipe(_path.ToList()));
                return;
            }
            // Toque: vale a tecla onde o dedo saiu, para corrigir arrastando de leve.
            var key = _grid.HitTest(ToUnits(pos)) ?? _pressed;
            if (key is not null && _pressed is not null && key.Kind is not (KeyKind.Backspace or KeyKind.Layer)) Tap(key);
        }
        finally
        {
            _pressed = null;
            _swiping = false;
            _layerSlide = false;
            _hover = null;
            _popup = null;
            _popupKey = null;
            _context = null;
            _path.Clear();
            _trail.Clear();
            InvalidateVisual();
        }
    }

    private void SwitchLayer(Layer layer)
    {
        _layer = layer;
        _grid = new KeyGrid(_layer, _settings.ShowExtras, _settings.NumberRow);
        InvalidateVisual();
    }

    private void OnLongPress()
    {
        _longPress.Stop();
        if (_pressed?.Kind != KeyKind.Letter || _swiping) return;
        _popup = KeyGrid.Variants(_pressed.Value[0]);
        _popupKey = _pressed;
        _popupIndex = 0;
        _trail.Clear();
        InvalidateVisual();
    }

    private void OnRepeat()
    {
        _repeat.Interval = TimeSpan.FromMilliseconds(60);
        if (_pressed?.Kind == KeyKind.Backspace) Apply(_engine.Session.Backspace());
        else _repeat.Stop();
    }

    private void Tap(KeyDef key)
    {
        var s = _engine.Session;
        if (key.Kind is KeyKind.Letter or KeyKind.Symbol or KeyKind.Punctuation or KeyKind.Space or KeyKind.Enter or KeyKind.Suggestion)
            SyncContext();
        switch (key.Kind)
        {
            case KeyKind.Letter:
            case KeyKind.Symbol:
                if (AnyModifier() && InputSender.VkFor(key.Value[0]) is var vk and not 0)
                {
                    var mods = CurrentModifiers();
                    if (s.Shift != ShiftState.Off) mods |= Modifiers.Shift;
                    InputSender.Press(vk, mods);
                    ClearOneShotModifiers();
                    s.Reset();
                    break;
                }
                if (key.Kind == KeyKind.Letter)
                    Apply(s.TypeLetter(key.Value));
                else
                    Apply(s.Symbol(key.Value));
                break;
            case KeyKind.Punctuation:
                Apply(s.Punctuation(key.Value[0]));
                break;
            case KeyKind.Space:
                Apply(s.Space());
                break;
            case KeyKind.Enter:
                Apply(s.Enter());
                break;
            case KeyKind.Shift:
                var now = DateTime.UtcNow;
                if (s.Shift == ShiftState.Locked) s.Shift = ShiftState.Off;
                else if ((now - _lastShiftTap).TotalMilliseconds < 350) s.Shift = ShiftState.Locked;
                else s.Shift = s.Shift == ShiftState.Off ? ShiftState.Once : ShiftState.Off;
                _lastShiftTap = now;
                break;
            case KeyKind.Language:
                _engine.SetLanguage(_engine.NextLanguage());
                LanguageChanged?.Invoke();
                break;
            case KeyKind.Suggestion:
                int slot = int.Parse(key.Value, CultureInfo.InvariantCulture);
                Apply(s.Pick(slot switch { 0 => 1, 1 => 0, _ => 2 }));
                break;
            case KeyKind.Modifier:
                ToggleModifier(key.Value);
                break;
            case KeyKind.Special:
                PressSpecial(key.Value);
                break;
            case KeyKind.Hide:
                HideRequested?.Invoke();
                break;
            case KeyKind.Menu:
                MenuRequested?.Invoke();
                break;
        }
    }

    private void PressSpecial(string name)
    {
        ushort vk = name switch
        {
            "esc" => InputSender.VK_ESCAPE,
            "tab" => InputSender.VK_TAB,
            "left" => InputSender.VK_LEFT,
            "right" => InputSender.VK_RIGHT,
            "up" => InputSender.VK_UP,
            "down" => InputSender.VK_DOWN,
            "del" => InputSender.VK_DELETE,
            _ => (ushort)0,
        };
        if (vk == 0) return;
        InputSender.Press(vk, CurrentModifiers());
        ClearOneShotModifiers();
        // O cursor saiu do lugar: a palavra em andamento não é mais a de antes.
        _engine.Session.Reset();
        _lastOutput = DateTime.UtcNow;
    }

    private void ToggleModifier(string name)
    {
        var (on, locked, last) = _mods[name];
        var now = DateTime.UtcNow;
        if (locked) _mods[name] = (false, false, now);
        else if (on && (now - last).TotalMilliseconds < 350) _mods[name] = (true, true, now);
        else _mods[name] = (!on, false, now);
    }

    private bool AnyModifier() => _mods.Values.Any(m => m.On);

    private Modifiers CurrentModifiers()
    {
        var m = Modifiers.None;
        if (_mods["ctrl"].On) m |= Modifiers.Ctrl;
        if (_mods["alt"].On) m |= Modifiers.Alt;
        if (_mods["win"].On) m |= Modifiers.Win;
        return m;
    }

    private void ClearOneShotModifiers()
    {
        foreach (var name in _mods.Keys.ToList())
            if (!_mods[name].Locked) _mods[name] = (false, false, _mods[name].LastTap);
    }

    private void Apply(EditOp op)
    {
        if (!op.IsEmpty)
        {
            InputSender.Apply(op);
            _lastOutput = DateTime.UtcNow;
        }
        InvalidateVisual();
    }
}
