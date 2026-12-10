using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Mboard.Engine;

namespace Mboard.App;

/// <summary>Tela de personalização. Cada mudança vale na hora e fica salva.</summary>
public sealed class SettingsWindow : Window
{
    private readonly Settings _s;
    private readonly StackPanel _panel = new() { Margin = new Thickness(18, 10, 18, 18) };
    private readonly List<FrameworkElement> _customColorRows = new();

    public event Action? CheckUpdatesRequested;
    public event Action? HotkeyChanged;

    public SettingsWindow(Settings settings)
    {
        _s = settings;
        Title = "Personalizar o mboard4win";
        Width = 460;
        Height = 720;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Build();
    }

    private void Changed() => _s.NotifyChanged();

    private void Build()
    {
        Section("Tema");
        Combo("Tema", Theme.Names.ToList(), () => _s.Theme, v =>
        {
            _s.Theme = v;
            foreach (var r in _customColorRows) r.Visibility = v == "Personalizado" ? Visibility.Visible : Visibility.Collapsed;
        });
        ColorRow("Fundo", () => _s.CustomBackground, v => _s.CustomBackground = v, p => p.Background);
        ColorRow("Teclas", () => _s.CustomKey, v => _s.CustomKey = v, p => p.Key);
        ColorRow("Teclas especiais", () => _s.CustomSpecial, v => _s.CustomSpecial = v, p => p.Special);
        ColorRow("Letras", () => _s.CustomText, v => _s.CustomText = v, p => p.Text);
        ColorRow("Destaque", () => _s.CustomAccent, v => _s.CustomAccent = v, p => p.Accent);
        foreach (var r in _customColorRows) r.Visibility = _s.Theme == "Personalizado" ? Visibility.Visible : Visibility.Collapsed;
        Check("Bordas nas teclas", () => _s.KeyBorders, v => _s.KeyBorders = v);
        Check("Mostrar o rastro do deslize", () => _s.ShowTrail, v => _s.ShowTrail = v);
        Check("Ampliar a tecla ao tocar", () => _s.KeyPopup, v => _s.KeyPopup = v);
        Slider("Arredondamento das teclas", 0, 20, 1, () => _s.KeyRadius, v => _s.KeyRadius = v, v => $"{v:0}");
        Slider("Espaço entre teclas", 0, 8, 0.5, () => _s.KeyGap, v => _s.KeyGap = v, v => $"{v:0.#}");
        Slider("Tamanho das letras", 0.7, 1.5, 0.05, () => _s.FontScale, v => _s.FontScale = v, v => $"{v * 100:0}%");

        Section("Tamanho");
        Slider("Largura da tecla", 36, 110, 1, () => _s.KeySize, v => _s.KeySize = v, v => $"{v:0} px");
        Slider("Altura da tecla", 0.7, 1.5, 0.05, () => _s.KeyHeightRatio, v => _s.KeyHeightRatio = v, v => $"{v * 100:0}%");
        Check("Linha de números", () => _s.NumberRow, v => _s.NumberRow = v);
        Check("Teclas de PC (Esc, Tab, Ctrl, Alt, Win, setas)", () => _s.ShowExtras, v => _s.ShowExtras = v);

        Section("Transparência");
        Slider("Opacidade normal", 0.2, 1, 0.05, () => _s.Opacity, v => _s.Opacity = v, v => $"{v * 100:0}%");
        Check("Ficar transparente quando parado", () => _s.IdleFade, v => _s.IdleFade = v);
        Slider("Depois de quanto tempo", 1, 60, 1, () => _s.IdleSeconds, v => _s.IdleSeconds = v, v => $"{v:0} s");
        Slider("Opacidade mínima", 0.05, 1, 0.05, () => _s.IdleOpacity, v => _s.IdleOpacity = v, v => $"{v * 100:0}%");
        Check("Depois, recolher no botão flutuante", () => _s.IdleCollapse, v => _s.IdleCollapse = v);
        Slider("Recolher depois de", 5, 300, 5, () => _s.IdleCollapseSeconds, v => _s.IdleCollapseSeconds = v, v => v < 60 ? $"{v:0} s" : $"{v / 60:0.#} min");

        Section("Digitação");
        Check("Digitação por deslize", () => _s.GestureTyping, v => _s.GestureTyping = v);
        Check("Autocorreção", () => _s.AutoCorrect, v => _s.AutoCorrect = v);
        Check("Primeira letra da frase maiúscula", () => _s.AutoCapitalize, v => _s.AutoCapitalize = v);
        Check("Dois espaços viram ponto final", () => _s.DoubleSpacePeriod, v => _s.DoubleSpacePeriod = v);
        Check("Ler o texto do campo (sabe onde está o cursor)", () => _s.ReadContext, v => _s.ReadContext = v);
        Slider("Tempo de segurar para acentos", 200, 1000, 20, () => _s.LongPressMs, v => _s.LongPressMs = (int)v, v => $"{v:0} ms");

        Section("Mostrar o teclado");
        Check("Botão flutuante quando o teclado está escondido", () => _s.ShowBubble, v => _s.ShowBubble = v);
        TextRow("Atalho (ex.: Ctrl+Alt+K, F8)", () => _s.Hotkey, v =>
        {
            if (!HotkeyText.TryParse(v, out _)) return false;
            _s.Hotkey = v;
            HotkeyChanged?.Invoke();
            return true;
        });
        var boot = new CheckBox { Content = "Iniciar com o Windows", IsChecked = Settings.StartWithWindows, Margin = new Thickness(0, 4, 0, 4) };
        boot.Click += (_, _) =>
        {
            try { Settings.StartWithWindows = boot.IsChecked == true; }
            catch (Exception) { boot.IsChecked = Settings.StartWithWindows; }
        };
        _panel.Children.Add(boot);

        Section("Atualizações");
        Check("Procurar versão nova sozinho", () => _s.CheckUpdates, v => _s.CheckUpdates = v);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        row.Children.Add(new TextBlock { Text = $"Versão instalada: {Updater.Current}", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
        var btn = new Button { Content = "Procurar agora", Padding = new Thickness(10, 3, 10, 3) };
        btn.Click += (_, _) => CheckUpdatesRequested?.Invoke();
        row.Children.Add(btn);
        _panel.Children.Add(row);

        Section("");
        var reset = new Button { Content = "Voltar a aparência ao padrão", Padding = new Thickness(10, 4, 10, 4), HorizontalAlignment = HorizontalAlignment.Left };
        reset.Click += (_, _) =>
        {
            var d = new Settings();
            _s.Theme = d.Theme; _s.KeyRadius = d.KeyRadius; _s.KeyGap = d.KeyGap; _s.FontScale = d.FontScale;
            _s.KeySize = d.KeySize; _s.KeyHeightRatio = d.KeyHeightRatio; _s.Opacity = d.Opacity;
            _s.IdleFade = d.IdleFade; _s.IdleSeconds = d.IdleSeconds; _s.IdleOpacity = d.IdleOpacity;
            _s.IdleCollapse = d.IdleCollapse; _s.IdleCollapseSeconds = d.IdleCollapseSeconds;
            _s.KeyBorders = d.KeyBorders; _s.ShowTrail = d.ShowTrail; _s.KeyPopup = d.KeyPopup;
            Changed();
            _panel.Children.Clear();
            _customColorRows.Clear();
            Build();
        };
        _panel.Children.Add(reset);
    }

    private void Section(string title)
    {
        if (title.Length == 0) { _panel.Children.Add(new Separator { Margin = new Thickness(0, 14, 0, 10) }); return; }
        _panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 16, 0, 6),
        });
    }

    private void Check(string label, Func<bool> get, Action<bool> set)
    {
        var c = new CheckBox { Content = label, IsChecked = get(), Margin = new Thickness(0, 4, 0, 4) };
        c.Click += (_, _) => { set(c.IsChecked == true); Changed(); };
        _panel.Children.Add(c);
    }

    private void Slider(string label, double min, double max, double step, Func<double> get, Action<double> set, Func<double, string> fmt)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
        var name = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var value = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
        var sl = new System.Windows.Controls.Slider
        {
            Minimum = min, Maximum = max, Value = Math.Clamp(get(), min, max),
            TickFrequency = step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center,
        };
        value.Text = fmt(sl.Value);
        sl.ValueChanged += (_, e) => { set(e.NewValue); value.Text = fmt(e.NewValue); Changed(); };
        Grid.SetColumn(sl, 1);
        Grid.SetColumn(value, 2);
        grid.Children.Add(name);
        grid.Children.Add(sl);
        grid.Children.Add(value);
        _panel.Children.Add(grid);
    }

    private void Combo(string label, IList<string> items, Func<string> get, Action<string> set)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        var cb = new ComboBox { ItemsSource = items, SelectedItem = get() };
        cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string v) { set(v); Changed(); } };
        Grid.SetColumn(cb, 1);
        grid.Children.Add(cb);
        _panel.Children.Add(grid);
    }

    private void TextRow(string label, Func<string> get, Func<string, bool> trySet)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        var tb = new TextBox { Text = get(), VerticalContentAlignment = VerticalAlignment.Center };
        tb.LostFocus += (_, _) =>
        {
            if (trySet(tb.Text.Trim())) { tb.ClearValue(Control.BorderBrushProperty); Changed(); }
            else tb.BorderBrush = Brushes.IndianRed;
        };
        Grid.SetColumn(tb, 1);
        grid.Children.Add(tb);
        _panel.Children.Add(grid);
    }

    private void ColorRow(string label, Func<string?> get, Action<string> set, Func<Theme.Palette, string> fallback)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock { Text = "  " + label, VerticalAlignment = VerticalAlignment.Center });
        string start = get() ?? fallback(Theme.Presets["Escuro"]);
        var swatch = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(4), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Theme.Parse(start, Colors.Black)),
        };
        var tb = new TextBox { Text = start, VerticalContentAlignment = VerticalAlignment.Center };
        tb.TextChanged += (_, _) =>
        {
            string t = tb.Text.Trim();
            if (t.Length is 7 or 6 && Theme.Parse(t, Colors.Transparent) is var c && c != Colors.Transparent)
            {
                swatch.Background = new SolidColorBrush(c);
                set(Theme.ToHex(c));
                Changed();
            }
        };
        Grid.SetColumn(swatch, 1);
        Grid.SetColumn(tb, 2);
        grid.Children.Add(swatch);
        grid.Children.Add(tb);
        _customColorRows.Add(grid);
        _panel.Children.Add(grid);
    }
}
