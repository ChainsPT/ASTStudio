using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ASTStudio.Models;

public sealed class GlobalHotkeyManager : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModNoRepeat = 0x4000;

    public const int IdMarker = 9101;
    public const int IdClip = 9102;
    public const int IdObsScene1 = 9103;
    public const int IdObsScene2 = 9104;
    public const int IdObsScene3 = 9105;
    public const int IdPanicBrb = 9106;
    public const int IdReplayBuffer = 9107;
    public const int IdSoundPad1 = 9201;
    public const int IdSoundPad6 = 9206;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private HwndSource? _source;
    private IntPtr _hwnd;
    private readonly List<int> _registeredIds = new();
    private bool _hooked;

    public event Action<int>? HotkeyPressed;

    public int RegisterDefaultHotkeys(Window window)
    {
        UnregisterAll();

        _hwnd = new WindowInteropHelper(window).Handle;
        if (_hwnd == IntPtr.Zero) return 0;

        _source = HwndSource.FromHwnd(_hwnd);
        if (_source != null && !_hooked)
        {
            _source.AddHook(WndProc);
            _hooked = true;
        }

        uint mods = ModControl | ModShift | ModNoRepeat;
        var map = new (int Id, uint Vk)[]
        {
            (IdMarker, 0x4D),    // Ctrl+Shift+M
            (IdClip, 0x43),      // Ctrl+Shift+C
            (IdObsScene1, 0x31), // Ctrl+Shift+1
            (IdObsScene2, 0x32), // Ctrl+Shift+2
            (IdObsScene3, 0x33), // Ctrl+Shift+3
            (IdPanicBrb, 0x50),  // Ctrl+Shift+P
            (IdReplayBuffer, 0x52) // Ctrl+Shift+R
        };

        foreach (var (id, vk) in map)
        {
            if (RegisterHotKey(_hwnd, id, mods, vk))
                _registeredIds.Add(id);
        }

        uint soundMods = ModControl | ModAlt | ModNoRepeat;
        for (int i = 0; i < 6; i++)
        {
            int sid = IdSoundPad1 + i;
            if (RegisterHotKey(_hwnd, sid, soundMods, (uint)(0x31 + i)))
                _registeredIds.Add(sid);
        }

        return _registeredIds.Count;
    }

    public void UnregisterAll()
    {
        if (_hwnd != IntPtr.Zero)
        {
            foreach (int id in _registeredIds)
            {
                try { UnregisterHotKey(_hwnd, id); } catch { }
            }
        }
        _registeredIds.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            int id = wParam.ToInt32();
            HotkeyPressed?.Invoke(id);
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        if (_source != null && _hooked)
        {
            _source.RemoveHook(WndProc);
            _hooked = false;
        }
    }
}
