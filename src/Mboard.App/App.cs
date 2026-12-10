using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Mboard.App;

public sealed class App : Application
{
    private Settings _settings = new();
    private EngineHost? _engine;
    private KeyboardWindow? _window;
    private Forms.NotifyIcon? _tray;
    private Forms.ContextMenuStrip? _menu;
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromMinutes(2) };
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
        _engine.Session.AutoCorrect = _settings.AutoCorrect;

        _window = new KeyboardWindow(_engine, _settings);
        _window.View.HideRequested += () => _window.Hide();
        _window.View.MenuRequested += () => _menu?.Show(Forms.Cursor.Position);
        _window.View.LanguageChanged += () =>
        {
            _settings.Language = _engine.Language;
            _settings.Save();
            RebuildMenu();
        };

        BuildTray();
        _window.Show();

        _autosave.Tick += (_, _) => SaveUser();
        _autosave.Start();
    }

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
            if (e.Button == Forms.MouseButtons.Left) _window?.Toggle();
        };
        RebuildMenu();
    }

    private void RebuildMenu()
    {
        if (_tray is null || _engine is null || _window is null) return;
        var m = new Forms.ContextMenuStrip();

        m.Items.Add(_window.IsVisible ? "Esconder teclado" : "Mostrar teclado", null, (_, _) => { _window.Toggle(); RebuildMenu(); });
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

        var size = new Forms.ToolStripMenuItem("Tamanho");
        foreach (var (label, px) in new[] { ("Pequeno", 44.0), ("Médio", 52.0), ("Grande", 60.0), ("Muito grande", 72.0), ("Enorme", 88.0) })
        {
            var item = new Forms.ToolStripMenuItem(label) { Checked = Math.Abs(_settings.KeySize - px) < 0.1 };
            item.Click += (_, _) =>
            {
                _settings.KeySize = px;
                _settings.Save();
                _window.View.SetKeyWidth(px);
                RebuildMenu();
            };
            size.DropDownItems.Add(item);
        }
        m.Items.Add(size);

        var extras = new Forms.ToolStripMenuItem("Teclas de PC (Ctrl, Alt, setas)") { Checked = _settings.ShowExtras };
        extras.Click += (_, _) =>
        {
            _settings.ShowExtras = !_settings.ShowExtras;
            _settings.Save();
            _window.View.SetShowExtras(_settings.ShowExtras);
            RebuildMenu();
        };
        m.Items.Add(extras);

        var auto = new Forms.ToolStripMenuItem("Autocorreção") { Checked = _settings.AutoCorrect };
        auto.Click += (_, _) =>
        {
            _settings.AutoCorrect = !_settings.AutoCorrect;
            _engine.Session.AutoCorrect = _settings.AutoCorrect;
            _settings.Save();
            RebuildMenu();
        };
        m.Items.Add(auto);

        var boot = new Forms.ToolStripMenuItem("Iniciar com o Windows") { Checked = SafeStartWithWindows() };
        boot.Click += (_, _) =>
        {
            try { Settings.StartWithWindows = !Settings.StartWithWindows; } catch (Exception ex) { Log(ex); }
            RebuildMenu();
        };
        m.Items.Add(boot);

        m.Items.Add(new Forms.ToolStripSeparator());
        m.Items.Add("Sair", null, (_, _) => Quit());

        var old = _menu;
        _menu = m;
        _tray.ContextMenuStrip = m;
        old?.Dispose();
    }

    private static bool SafeStartWithWindows()
    {
        try { return Settings.StartWithWindows; } catch (Exception) { return false; }
    }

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
