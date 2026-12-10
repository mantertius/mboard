using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Mboard.App;

public sealed class App : Application
{
    private Settings _settings = new();
    private EngineHost? _engine;
    private KeyboardWindow? _window;
    private BubbleWindow? _bubble;
    private GlobalHotkey? _hotkey;
    private SettingsWindow? _settingsWindow;
    private Forms.NotifyIcon? _tray;
    private Forms.ContextMenuStrip? _menu;
    private ReleaseInfo? _pendingUpdate;
    /// <summary>Escondido por inatividade: o botão aparece mesmo com ele desligado.</summary>
    private bool _collapsed;
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromMinutes(2) };
    private readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromHours(6) };
    private static Mutex? _single;

    [STAThread]
    public static void Main()
    {
        _single = new Mutex(true, "mboard4win-single-instance", out bool first);
        if (!first) return;
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Run();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ex) =>
        {
            Log(ex.Exception);
            ex.Handled = true;
        };

        _settings = Settings.Load();
        _engine = new EngineHost(_settings.Language);

        _window = new KeyboardWindow(_engine, _settings);
        _window.View.HideRequested += HideKeyboard;
        _window.View.MenuRequested += () => _menu?.Show(Forms.Cursor.Position);
        _window.View.LanguageChanged += () =>
        {
            _settings.Language = _engine.Language;
            _settings.Save();
            RebuildMenu();
        };
        _window.IsVisibleChanged += (_, _) => { if (_window.IsVisible) _collapsed = false; UpdateBubble(); RebuildMenu(); };
        _window.CollapseRequested += () =>
        {
            _collapsed = true;
            _window.Hide();
        };

        _bubble = new BubbleWindow(_settings);
        _bubble.Clicked += ToggleKeyboard;

        _hotkey = new GlobalHotkey();
        _hotkey.Pressed += ToggleKeyboard;
        ApplyHotkey(quiet: true);

        _settings.Changed += OnSettingsChanged;

        BuildTray();
        _window.Show();

        _autosave.Tick += (_, _) => SaveUser();
        _autosave.Start();
        _updateTimer.Tick += (_, _) => _ = CheckUpdates(manual: false);
        _updateTimer.Start();
        // Primeira procura um pouco depois de abrir, para não atrasar o início.
        var first = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        first.Tick += (_, _) => { first.Stop(); _ = CheckUpdates(manual: false); };
        first.Start();
    }

    private void OnSettingsChanged()
    {
        _window?.ApplySettings();
        _bubble?.InvalidateVisual();
        UpdateBubble();
        RebuildMenu();
    }

    private void ToggleKeyboard()
    {
        if (_window is null) return;
        _window.Toggle();
    }

    private void HideKeyboard() => _window?.Hide();

    private void UpdateBubble()
    {
        if (_bubble is null || _window is null) return;
        bool show = (_settings.ShowBubble || _collapsed) && !_window.IsVisible;
        if (show && !_bubble.IsVisible) _bubble.Show();
        else if (!show && _bubble.IsVisible) _bubble.Hide();
    }

    private void ApplyHotkey(bool quiet)
    {
        if (_hotkey is null) return;
        if (!_hotkey.Set(_settings.Hotkey) && !quiet)
            _tray?.ShowBalloonTip(4000, "mboard4win", $"Não deu para usar o atalho {_settings.Hotkey}: é inválido ou outro programa já usa.", Forms.ToolTipIcon.Warning);
    }

    // ------------------------------------------------------------------ bandeja

    private void BuildTray()
    {
        _tray = new Forms.NotifyIcon
        {
            Text = "mboard4win",
            Icon = LoadIcon(),
            Visible = true,
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) ToggleKeyboard();
        };
        _tray.BalloonTipClicked += (_, _) =>
        {
            if (_pendingUpdate is not null) _ = InstallUpdate(_pendingUpdate);
        };
        RebuildMenu();
    }

    private void RebuildMenu()
    {
        if (_tray is null || _engine is null || _window is null) return;
        var m = new Forms.ContextMenuStrip();

        m.Items.Add(_window.IsVisible ? "Esconder teclado" : "Mostrar teclado", null, (_, _) => ToggleKeyboard());
        m.Items.Add(new Forms.ToolStripSeparator());

        var lang = new Forms.ToolStripMenuItem("Idioma");
        foreach (var l in _engine.Languages)
        {
            var item = new Forms.ToolStripMenuItem(l == "pt-BR" ? "Português (Brasil)" : "English") { Checked = l == _engine.Language };
            item.Click += (_, _) =>
            {
                _engine.SetLanguage(l);
                _settings.Language = l;
                _settings.Save();
                _window.View.InvalidateVisual();
                RebuildMenu();
            };
            lang.DropDownItems.Add(item);
        }
        m.Items.Add(lang);

        var theme = new Forms.ToolStripMenuItem("Tema");
        foreach (var name in Theme.Names)
        {
            var item = new Forms.ToolStripMenuItem(name) { Checked = name == _settings.Theme };
            item.Click += (_, _) => { _settings.Theme = name; _settings.NotifyChanged(); };
            theme.DropDownItems.Add(item);
        }
        m.Items.Add(theme);

        AddToggle(m, "Autocorreção", () => _settings.AutoCorrect, v => _settings.AutoCorrect = v);
        AddToggle(m, "Maiúscula no começo da frase", () => _settings.AutoCapitalize, v => _settings.AutoCapitalize = v);
        AddToggle(m, "Transparente quando parado", () => _settings.IdleFade, v => _settings.IdleFade = v);
        AddToggle(m, "Recolher no botão quando parado", () => _settings.IdleCollapse, v => _settings.IdleCollapse = v);
        AddToggle(m, "Botão flutuante", () => _settings.ShowBubble, v => _settings.ShowBubble = v);

        m.Items.Add("Personalizar...", null, (_, _) => OpenSettings());
        m.Items.Add(new Forms.ToolStripSeparator());

        if (_pendingUpdate is not null)
            m.Items.Add($"Atualizar para {_pendingUpdate.Tag}", null, (_, _) => _ = InstallUpdate(_pendingUpdate));
        else
            m.Items.Add("Procurar atualização", null, (_, _) => _ = CheckUpdates(manual: true));
        m.Items.Add("Sair", null, (_, _) => Quit());

        var old = _menu;
        _menu = m;
        _tray.ContextMenuStrip = m;
        old?.Dispose();
    }

    private void AddToggle(Forms.ContextMenuStrip m, string label, Func<bool> get, Action<bool> set)
    {
        var item = new Forms.ToolStripMenuItem(label) { Checked = get() };
        item.Click += (_, _) => { set(!get()); _settings.NotifyChanged(); };
        m.Items.Add(item);
    }

    private void OpenSettings()
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(_settings);
        _settingsWindow.HotkeyChanged += () => ApplyHotkey(quiet: false);
        _settingsWindow.CheckUpdatesRequested += () => _ = CheckUpdates(manual: true);
        _settingsWindow.Show();
    }

    // ------------------------------------------------------------------ atualização

    private async Task CheckUpdates(bool manual)
    {
        if (!manual && !_settings.CheckUpdates) return;
        try
        {
            var r = await Updater.CheckAsync(manual ? null : _settings.SkippedVersion);
            if (r is null)
            {
                if (manual) _tray?.ShowBalloonTip(3000, "mboard4win", $"Você já tem a versão mais nova ({Updater.Current}).", Forms.ToolTipIcon.Info);
                return;
            }
            _pendingUpdate = r;
            RebuildMenu();
            _tray?.ShowBalloonTip(8000, "Versão nova do mboard4win",
                $"A versão {r.Tag} está disponível. Clique aqui para atualizar.", Forms.ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            Log(ex);
            if (manual) _tray?.ShowBalloonTip(3000, "mboard4win", "Não consegui procurar atualização agora.", Forms.ToolTipIcon.Warning);
        }
    }

    private async Task InstallUpdate(ReleaseInfo r)
    {
        try
        {
            _tray?.ShowBalloonTip(3000, "mboard4win", $"Baixando a versão {r.Tag}...", Forms.ToolTipIcon.Info);
            await Updater.InstallAsync(r);
            Quit();
        }
        catch (Exception ex)
        {
            Log(ex);
            _tray?.ShowBalloonTip(5000, "mboard4win", "A atualização falhou. Abrindo a página da versão para baixar à mão.", Forms.ToolTipIcon.Warning);
            if (!string.IsNullOrEmpty(r.PageUrl))
                Process.Start(new ProcessStartInfo(r.PageUrl) { UseShellExecute = true });
        }
    }

    // ------------------------------------------------------------------ resto

    private static Icon LoadIcon()
    {
        try
        {
            var info = GetResourceStream(new Uri("pack://application:,,,/mboard4win.ico"));
            if (info is not null) return new Icon(info.Stream);
        }
        catch (Exception) { /* usa o ícone padrão */ }
        return SystemIcons.Application;
    }

    private void SaveUser()
    {
        try { _engine?.SaveUser(); } catch (Exception ex) { Log(ex); }
    }

    private void Quit()
    {
        SaveUser();
        _hotkey?.Dispose();
        if (_tray is not null) _tray.Visible = false;
        _tray?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SaveUser();
        base.OnExit(e);
    }

    private static void Log(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.AppendAllText(Path.Combine(Settings.Folder, "erros.log"), $"{DateTime.Now:O} {ex}\n");
        }
        catch (Exception) { /* sem onde registrar */ }
    }
}
