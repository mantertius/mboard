using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Mboard.Engine;
using static Mboard.App.NativeMethods;

namespace Mboard.App;

/// <summary>Janela flutuante que nunca pega o foco: o texto continua indo para a janela
/// onde a pessoa estava escrevendo. Fica translúcida depois de um tempo sem uso.</summary>
public sealed class KeyboardWindow : Window
{
    private readonly Settings _settings;
    private readonly DispatcherTimer _focusWatch = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _idle = new();
    private IntPtr _hwnd;
    private IntPtr _lastForeground;
    private bool _faded;
    private DateTime _lastActivity = DateTime.UtcNow;

    /// <summary>Segundo estágio de inatividade: o app esconde o teclado e mostra o botão.</summary>
    public event Action? CollapseRequested;

    public KeyboardView View { get; }

    public KeyboardWindow(EngineHost engine, Settings settings)
    {
        _settings = settings;
        Title = "mboard4win";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight;

        View = new KeyboardView(engine, settings);
        Content = View;
        View.DragBy += (dx, dy) => { Left += dx; Top += dy; };
        View.DragEnded += SavePosition;
        View.Activity += Wake;
        MouseEnter += (_, _) => Wake();

        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) => PlaceWindow();
        IsVisibleChanged += (_, _) => { if (IsVisible) Wake(); };
        _focusWatch.Tick += (_, _) => WatchForeground();
        _idle.Tick += (_, _) => OnIdleTick();
        ApplySettings();
    }

    /// <summary>Relê a personalização e redesenha.</summary>
    public void ApplySettings()
    {
        View.ApplySettings();
        Wake();
    }

    private double FullOpacity => Math.Clamp(_settings.Opacity, 0.2, 1);

    private IdleStages Stages => new(_settings.IdleFade, Math.Clamp(_settings.IdleSeconds, 1, 600),
        _settings.IdleCollapse, Math.Clamp(_settings.IdleCollapseSeconds, 1, 3600));

    private double IdleFor => (DateTime.UtcNow - _lastActivity).TotalSeconds;

    /// <summary>Volta à opacidade normal e recomeça a contar o tempo sem uso.</summary>
    private void Wake()
    {
        _lastActivity = DateTime.UtcNow;
        if (_faded || Math.Abs(Opacity - FullOpacity) > 0.001)
        {
            BeginAnimation(OpacityProperty, null);
            Opacity = FullOpacity;
            _faded = false;
        }
        Schedule();
    }

    private void Schedule()
    {
        _idle.Stop();
        if (!IsVisible) return;
        double? next = Stages.NextChange(IdleFor);
        if (next is null) return;
        _idle.Interval = TimeSpan.FromSeconds(Math.Max(0.2, next.Value));
        _idle.Start();
    }

    private void OnIdleTick()
    {
        _idle.Stop();
        // Mouse em cima conta como uso: não some debaixo do dedo.
        if (IsMouseOver || IsMouseCaptured || View.IsMouseCaptured) { Wake(); return; }
        switch (Stages.At(IdleFor))
        {
            case IdleStage.Collapsed:
                CollapseRequested?.Invoke();
                return;
            case IdleStage.Faded when !_faded:
                double target = Math.Clamp(_settings.IdleOpacity, 0.05, FullOpacity);
                _faded = true;
                BeginAnimation(OpacityProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(600)) { FillBehavior = FillBehavior.HoldEnd });
                break;
        }
        Schedule();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        long ex = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
        ex |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(ex));
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        _focusWatch.Start();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(MA_NOACTIVATE);
        }
        return IntPtr.Zero;
    }

    private void WatchForeground()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == _hwnd) return;
        if (fg != _lastForeground)
        {
            if (_lastForeground != IntPtr.Zero) View.ContextLost();
            _lastForeground = fg;
        }
    }

    private void PlaceWindow()
    {
        var area = SystemParameters.WorkArea;
        double left = _settings.Left ?? area.Left + (area.Width - ActualWidth) / 2;
        double top = _settings.Top ?? area.Bottom - ActualHeight - 12;
        // Se a tela mudou e a posição salva ficou fora, volta para baixo no meio.
        if (left > area.Right - 40 || left + ActualWidth < area.Left + 40 || top > area.Bottom - 40 || top < area.Top - ActualHeight + 40)
        {
            left = area.Left + (area.Width - ActualWidth) / 2;
            top = area.Bottom - ActualHeight - 12;
        }
        Left = left;
        Top = top;
    }

    private void SavePosition()
    {
        _settings.Left = Left;
        _settings.Top = Top;
        _settings.Save();
    }

    public void Toggle()
    {
        if (IsVisible) Hide();
        else Show();
    }
}
