using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Mboard.Engine;

namespace Mboard.App;

/// <summary>O teclado desenhado à mão: teclas, sugestões, rastro do deslize e o balão
/// de acentos. Recebe mouse, caneta e toque (o toque chega promovido a mouse).</summary>
public sealed class KeyboardView : FrameworkElement
{
    private static readonly Brush Background = Frozen(Color.FromRgb(0x1C, 0x1D, 0x22));
    private static readonly Brush KeyFill = Frozen(Color.FromRgb(0x33, 0x35, 0x3D));
    private static readonly Brush SpecialFill = Frozen(Color.FromRgb(0x25, 0x27, 0x2E));
    private static readonly Brush PressedFill = Frozen(Color.FromRgb(0x4A, 0x4D, 0x58));
    private static readonly Brush AccentFill = Frozen(Color.FromRgb(0x2F, 0x9E, 0x8F));
    private static readonly Brush TextBrush = Frozen(Color.FromRgb(0xEC, 0xEC, 0xEE));
    private static readonly Brush DimText = Frozen(Color.FromRgb(0x9A, 0x9C, 0xA6));
    private static readonly Brush TrailBrush = Frozen(Color.FromArgb(0xB0, 0x2F, 0x9E, 0x8F));
    private static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    private readonly EngineHost _engine;
    private KeyGrid _grid;
    private Layer _layer = Layer.Letters;
    private bool _showExtras;

    // Estado do toque em andamento.
    private KeyDef? _pressed;
    private Point _pressPos;
    private readonly List<PointD> _path = new();
    private readonly List<Point> _trail = new();
    private bool _swiping;
    private bool _draggingWindow;
    private Point _dragStart;
    private IReadOnlyList<string>? _popup;
    private KeyDef? _popupKey;
    private int _popupIndex;

    private readonly DispatcherTimer _longPress = new() { Interval = TimeSpan.FromMilliseconds(420) };
    private readonly DispatcherTimer _repeat = new();
    private DateTime _lastShiftTap = DateTime.MinValue;
    private readonly Dictionary<string, (bool On, bool Locked, DateTime LastTap)> _mods = new()
    {
        ["ctrl"] = (false, false, DateTime.MinValue),
        ["alt"] = (false, false, DateTime.MinValue),
        ["win"] = (false, false, DateTime.MinValue),
    };

    public double KeyWidth { get; private set; }
    public double KeyHeight => KeyWidth * 1.05;

    public event Action? HideRequested;
    public event Action? MenuRequested;
    public event Action<double, double>? DragBy;
    public event Action? DragEnded;
    public event Action? LanguageChanged;

    public KeyboardView(EngineHost engine, double keyWidth, bool showExtras)
    {
        _engine = engine;
        KeyWidth = keyWidth;
        _showExtras = showExtras;
        _grid = new KeyGrid(_layer, showExtras);
        Focusable = false;
        Stylus.SetIsPressAndHoldEnabled(this, false);
        Stylus.SetIsFlicksEnabled(this, false);
        Stylus.SetIsTapFeedbackEnabled(this, false);
        _longPress.Tick += (_, _) => OnLongPress();
        _repeat.Tick += (_, _) => OnRepeat();
        UpdateSize();
    }

    public void SetKeyWidth(double w) { KeyWidth = w; UpdateSize(); }

    public void SetShowExtras(bool v)
    {
        _showExtras = v;
        _grid = new KeyGrid(_layer, v);
        UpdateSize();
    }

    private void UpdateSize()
    {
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
        dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var s = _engine.Session;
        bool upper = s.UpperNext;

        foreach (var k in _grid.Keys)
        {
            var r = ToPixels(k.Rect);
            var inner = new Rect(r.X + 3, r.Y + 3, Math.Max(0, r.Width - 6), Math.Max(0, r.Height - 6));
            switch (k.Kind)
            {
                case KeyKind.Suggestion:
                    DrawSuggestion(dc, k, inner, dip);
                    continue;
                case KeyKind.Grip:
                    DrawText(dc, "::", inner, DimText, Face, KeyHeight * 0.3, dip);
                    continue;
                case KeyKind.Menu:
                case KeyKind.Hide:
                    DrawText(dc, k.Label, inner, DimText, Face, KeyHeight * 0.3, dip);
                    continue;
            }

            Brush fill = k.Kind is KeyKind.Letter or KeyKind.Symbol or KeyKind.Space or KeyKind.Punctuation ? KeyFill : SpecialFill;
            if (k.Kind == KeyKind.Enter) fill = AccentFill;
            if (k.Kind == KeyKind.Shift && s.Shift != ShiftState.Off) fill = AccentFill;
            if (k.Kind == KeyKind.Modifier && _mods[k.Value].On) fill = AccentFill;
            if (ReferenceEquals(k, _pressed) && !_swiping) fill = PressedFill;
            dc.DrawRoundedRectangle(fill, null, inner, 6, 6);

            string label = k.Kind switch
            {
                KeyKind.Letter => upper ? k.Label.ToUpperInvariant() : k.Label,
                KeyKind.Language => _engine.Language == "pt-BR" ? "PT" : "EN",
                KeyKind.Space => _engine.Language == "pt-BR" ? "português" : "English",
                KeyKind.Shift => s.Shift == ShiftState.Locked ? "CAPS" : "Shift",
                KeyKind.Backspace => "Apagar",
                _ => k.Label,
            };
            double size = k.Kind is KeyKind.Letter or KeyKind.Symbol or KeyKind.Punctuation ? KeyHeight * 0.38 : KeyHeight * 0.24;
            var brush = k.Kind == KeyKind.Space ? DimText : TextBrush;
            DrawText(dc, label, inner, brush, Face, size, dip);
        }

        if (_trail.Count > 1)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(_trail[0], false, false);
                g.PolyLineTo(_trail.Skip(1).ToList(), true, true);
            }
            var pen = new Pen(TrailBrush, KeyWidth * 0.12) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, pen, geo);
        }

        if (_popup is not null && _popupKey is not null) DrawPopup(dc, dip);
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
        if (ReferenceEquals(k, _pressed)) dc.DrawRoundedRectangle(PressedFill, null, r, 6, 6);
        DrawText(dc, text, r, TextBrush, index == 0 ? Bold : Face, KeyHeight * 0.3, dip);
        if (slot < 2)
            dc.DrawRectangle(SpecialFill, null, new Rect(r.Right + 2, r.Y + r.Height * 0.25, 1, r.Height * 0.5));
    }

    private void DrawPopup(DrawingContext dc, double dip)
    {
        var kr = ToPixels(_popupKey!.Rect);
        double w = KeyWidth, h = KeyHeight;
        double total = w * _popup!.Count;
        double x = Math.Clamp(kr.X + kr.Width / 2 - total / 2, 0, Math.Max(0, ActualWidth - total));
        double y = Math.Max(0, kr.Y - h);
        dc.DrawRoundedRectangle(SpecialFill, new Pen(AccentFill, 1), new Rect(x, y, total, h), 8, 8);
        bool upper = _engine.Session.UpperNext;
        for (int i = 0; i < _popup.Count; i++)
        {
            var cell = new Rect(x + i * w + 3, y + 3, w - 6, h - 6);
            if (i == _popupIndex) dc.DrawRoundedRectangle(AccentFill, null, cell, 6, 6);
            string v = upper ? _popup[i].ToUpperInvariant() : _popup[i];
            DrawText(dc, v, cell, TextBrush, Face, h * 0.38, dip);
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
        if (string.IsNullOrEmpty(text) || r.Width <= 0) return;
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, dip)
        {
            MaxTextWidth = r.Width,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
        };
        dc.DrawText(ft, new Point(r.X, r.Y + (r.Height - ft.Height) / 2));
    }

    // ------------------------------------------------------------------ entrada

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(this);
        var key = _grid.HitTest(ToUnits(pos));
        _pressed = key;
        _pressPos = pos;
        _swiping = false;
        _path.Clear();
        _trail.Clear();
        CaptureMouse();
        e.Handled = true;
        if (key is null) return;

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
                Apply(_engine.Session.Backspace());
                _repeat.Interval = TimeSpan.FromMilliseconds(450);
                _repeat.Start();
                break;
        }
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(this);

        if (_draggingWindow)
        {
            DragBy?.Invoke(pos.X - _dragStart.X, pos.Y - _dragStart.Y);
            return;
        }

        if (_popup is not null)
        {
            var pr = PopupRect();
            _popupIndex = pos.X < pr.X || pos.X > pr.Right ? -1 : Math.Clamp((int)((pos.X - pr.X) / KeyWidth), 0, _popup.Count - 1);
            InvalidateVisual();
            return;
        }

        if (_pressed?.Kind != KeyKind.Letter || _engine.Session == null) return;
        if (!_swiping && (pos - _pressPos).Length / KeyWidth > SwipeDecoder.MinSwipeLength)
        {
            _swiping = true;
            _longPress.Stop();
        }
        _path.Add(_grid.ToLetterSpace(ToUnits(pos)));
        _trail.Add(pos);
        if (_swiping) InvalidateVisual();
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
            if (_popup is not null)
            {
                if (_popupIndex >= 0) Apply(_engine.Session.TypeLetter(_popup[_popupIndex]));
                return;
            }
            if (_swiping)
            {
                if (AnyModifier()) { ClearOneShotModifiers(); return; }
                Apply(_engine.Session.Swipe(_path.ToList()));
                return;
            }
            // Toque: vale a tecla onde o dedo saiu, para corrigir arrastando de leve.
            var key = _grid.HitTest(ToUnits(pos)) ?? _pressed;
            if (key is not null && _pressed is not null && key.Kind != KeyKind.Backspace) Tap(key);
        }
        finally
        {
            _pressed = null;
            _swiping = false;
            _popup = null;
            _popupKey = null;
            _path.Clear();
            _trail.Clear();
            InvalidateVisual();
        }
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
                if (key.Kind == KeyKind.Letter || (key.Value == "'" && s.CurrentWord.Length > 0 && _engine.Language == "en"))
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
            case KeyKind.Layer:
                _layer = _layer == Layer.Letters ? Layer.Symbols : Layer.Letters;
                _grid = new KeyGrid(_layer, _showExtras);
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
        if (!op.IsEmpty) InputSender.Apply(op);
        InvalidateVisual();
    }
}
