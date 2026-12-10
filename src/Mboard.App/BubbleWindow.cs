using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using static Mboard.App.NativeMethods;

namespace Mboard.App;

/// <summary>Botão redondo flutuante que mostra e esconde o teclado. Arrastável; não pega
/// o foco, então dá para tocar nele sem tirar o cursor do campo de texto.</summary>
public sealed class BubbleWindow : Window
{
    private const double Size = 52;
    private readonly Settings _settings;
    private Point _down;
    private bool _dragging;

    public event Action? Clicked;

    public BubbleWindow(Settings settings)
    {
        _settings = settings;
        Title = "mboard4win - botão";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        Width = Size;
        Height = Size;
        Opacity = 0.85;
        Cursor = Cursors.Hand;
        ToolTip = "Mostrar ou esconder o teclado";
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST));
            HwndSource.FromHwnd(hwnd)?.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg != WM_MOUSEACTIVATE) return IntPtr.Zero;
                handled = true;
                return new IntPtr(MA_NOACTIVATE);
            });
        };
        Loaded += (_, _) => Place();
        MouseEnter += (_, _) => Opacity = 1;
        MouseLeave += (_, _) => Opacity = 0.85;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var theme = Theme.From(_settings);
        var center = new Point(Size / 2, Size / 2);
        dc.DrawEllipse(theme.Accent, new Pen(theme.Background, 2), center, Size / 2 - 2, Size / 2 - 2);
        // Desenho de um tecladinho: três fileiras de teclas.
        var pen = new Pen(theme.AccentText, 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        for (int r = 0; r < 3; r++)
        {
            double y = Size * (0.38 + r * 0.12);
            int n = r == 2 ? 1 : 4;
            double w = r == 2 ? Size * 0.3 : Size * 0.07;
            double total = r == 2 ? w : n * w + (n - 1) * Size * 0.05;
            double x = (Size - total) / 2;
            for (int i = 0; i < n; i++)
            {
                double x0 = x + i * (w + Size * 0.05);
                dc.DrawLine(pen, new Point(x0, y), new Point(x0 + w, y));
            }
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _down = e.GetPosition(this);
        _dragging = false;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured) return;
        var p = e.GetPosition(this);
        var d = p - _down;
        if (!_dragging && d.Length < 6) return;
        _dragging = true;
        Left += d.X;
        Top += d.Y;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ReleaseMouseCapture();
        e.Handled = true;
        if (_dragging)
        {
            _settings.BubbleLeft = Left;
            _settings.BubbleTop = Top;
            _settings.Save();
            return;
        }
        Clicked?.Invoke();
    }

    private void Place()
    {
        var area = SystemParameters.WorkArea;
        double left = _settings.BubbleLeft ?? area.Right - Size - 16;
        double top = _settings.BubbleTop ?? area.Bottom - Size - 80;
        if (left < area.Left || left > area.Right - Size || top < area.Top || top > area.Bottom - Size)
        {
            left = area.Right - Size - 16;
            top = area.Bottom - Size - 80;
        }
        Left = left;
        Top = top;
    }
}
