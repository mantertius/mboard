using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Mboard.Engine;
using static Mboard.App.NativeMethods;

namespace Mboard.App;

[Flags]
public enum Modifiers { None = 0, Ctrl = 1, Alt = 2, Win = 4, Shift = 8 }

/// <summary>Manda teclas para a janela em foco pelo SendInput.</summary>
public static class InputSender
{
    public const ushort VK_BACK = 0x08, VK_TAB = 0x09, VK_RETURN = 0x0D, VK_SHIFT = 0x10,
        VK_CONTROL = 0x11, VK_MENU = 0x12, VK_ESCAPE = 0x1B, VK_LEFT = 0x25, VK_UP = 0x26,
        VK_RIGHT = 0x27, VK_DOWN = 0x28, VK_DELETE = 0x2E, VK_LWIN = 0x5B, VK_HOME = 0x24,
        VK_END = 0x23, VK_PRIOR = 0x21, VK_NEXT = 0x22;

    private static readonly HashSet<ushort> Extended = new()
    {
        VK_LEFT, VK_UP, VK_RIGHT, VK_DOWN, VK_DELETE, VK_HOME, VK_END, VK_PRIOR, VK_NEXT, VK_LWIN
    };

    private static INPUT Key(ushort vk, bool up)
    {
        uint flags = up ? KEYEVENTF_KEYUP : 0;
        if (Extended.Contains(vk)) flags |= KEYEVENTF_EXTENDEDKEY;
        return new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = flags } } };
    }

    private static INPUT Unicode(char c, bool up) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion { ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE | (up ? KEYEVENTF_KEYUP : 0) } }
    };

    private static void Send(List<INPUT> inputs)
    {
        if (inputs.Count == 0) return;
        SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
    }

    public static void Apply(EditOp op)
    {
        var list = new List<INPUT>();
        for (int i = 0; i < op.Backspaces; i++)
        {
            list.Add(Key(VK_BACK, false));
            list.Add(Key(VK_BACK, true));
        }
        foreach (char c in op.Text)
        {
            list.Add(Unicode(c, false));
            list.Add(Unicode(c, true));
        }
        if (op.PressEnter)
        {
            list.Add(Key(VK_RETURN, false));
            list.Add(Key(VK_RETURN, true));
        }
        Send(list);
    }

    /// <summary>Tecla virtual com modificadores (ex.: Ctrl+C, Alt+Tab, seta).</summary>
    public static void Press(ushort vk, Modifiers mods = Modifiers.None)
    {
        var list = new List<INPUT>();
        var held = new List<ushort>();
        if (mods.HasFlag(Modifiers.Ctrl)) held.Add(VK_CONTROL);
        if (mods.HasFlag(Modifiers.Alt)) held.Add(VK_MENU);
        if (mods.HasFlag(Modifiers.Shift)) held.Add(VK_SHIFT);
        if (mods.HasFlag(Modifiers.Win)) held.Add(VK_LWIN);
        foreach (var m in held) list.Add(Key(m, false));
        list.Add(Key(vk, false));
        list.Add(Key(vk, true));
        for (int i = held.Count - 1; i >= 0; i--) list.Add(Key(held[i], true));
        Send(list);
    }

    /// <summary>Tecla virtual de uma letra ou número, para atalhos; 0 se não houver.</summary>
    public static ushort VkFor(char c)
    {
        c = char.ToUpperInvariant(c);
        if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') return c;
        return 0;
    }
}
