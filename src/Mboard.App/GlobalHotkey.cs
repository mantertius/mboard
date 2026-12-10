using System;
using System.Windows.Interop;
using static Mboard.App.NativeMethods;

namespace Mboard.App;

/// <summary>Atalho de teclado global (ex.: Ctrl+Alt+K) que funciona em qualquer programa.</summary>
public sealed class GlobalHotkey : IDisposable
{
    private const int Id = 0x4D42;
    private readonly HwndSource _source;
    private bool _registered;

    public event Action? Pressed;

    public GlobalHotkey()
    {
        // Janela só de mensagens: não aparece em lugar nenhum.
        _source = new HwndSource(new HwndSourceParameters("mboard4win-hotkey") { ParentWindow = new IntPtr(-3) });
        _source.AddHook(WndProc);
    }

    /// <summary>Registra o atalho. Devolve false se o texto for inválido ou se outro
    /// programa já usa essa combinação.</summary>
    public bool Set(string? text)
    {
        Clear();
        if (!Mboard.Engine.HotkeyText.TryParse(text, out var parsed)) return false;
        uint mods = MOD_NOREPEAT;
        if (parsed.Ctrl) mods |= MOD_CONTROL;
        if (parsed.Alt) mods |= MOD_ALT;
        if (parsed.Shift) mods |= MOD_SHIFT;
        if (parsed.Win) mods |= MOD_WIN;
        _registered = RegisterHotKey(_source.Handle, Id, mods, parsed.VirtualKey);
        return _registered;
    }

    private void Clear()
    {
        if (_registered) UnregisterHotKey(_source.Handle, Id);
        _registered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == Id)
        {
            handled = true;
            Pressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Clear();
        _source.Dispose();
    }
}
