using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace PoE2Companion.Windows;

public sealed record RegisteredHotkey(
    string ActionId,
    ModifierKeys Modifiers,
    Key Key,
    bool OnlyWhenGameFocused);

/// <summary>
/// Low-level Win32 keyboard hook service for global overlay hotkeys.
/// </summary>
public sealed class GlobalHotkeyService : IDisposable
{
    private readonly List<RegisteredHotkey> _bindings = [];
    private readonly Func<bool> _isGameFocused;
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private IntPtr _hookHandle = IntPtr.Zero;

    public event EventHandler<string>? HotkeyTriggered;

    public GlobalHotkeyService(Func<bool> isGameFocused)
    {
        _isGameFocused = isGameFocused;
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hookHandle != IntPtr.Zero)
            return;

        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        var hMod = NativeMethods.GetModuleHandle(module?.ModuleName);
        _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, hMod, 0);
    }

    public void Stop()
    {
        if (_hookHandle == IntPtr.Zero)
            return;
        NativeMethods.UnhookWindowsHookEx(_hookHandle);
        _hookHandle = IntPtr.Zero;
    }

    public void SetBindings(IEnumerable<(string ActionId, string Gesture, bool OnlyWhenGameFocused)> bindings)
    {
        _bindings.Clear();
        foreach (var (actionId, gesture, onlyGame) in bindings)
        {
            if (TryParseGesture(gesture, out var mods, out var key))
                _bindings.Add(new RegisteredHotkey(actionId, mods, key, onlyGame));
        }
    }

    public static bool TryParseGesture(string? gesture, out ModifierKeys modifiers, out Key key)
    {
        modifiers = ModifierKeys.None;
        key = Key.None;

        if (string.IsNullOrWhiteSpace(gesture))
            return false;

        var parts = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase))
                modifiers |= ModifierKeys.Control;
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                modifiers |= ModifierKeys.Alt;
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                modifiers |= ModifierKeys.Shift;
            else if (Enum.TryParse<Key>(part, ignoreCase: true, out var parsedKey))
                key = parsedKey;
            else
                return false;
        }

        return key != Key.None;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == (IntPtr)NativeMethods.WM_KEYDOWN || wParam == (IntPtr)NativeMethods.WM_SYSKEYDOWN))
        {
            var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
            var key = KeyInterop.KeyFromVirtualKey((int)info.vkCode);
            var mods = GetCurrentModifiers();

            foreach (var binding in _bindings)
            {
                if (binding.Key == key && binding.Modifiers == mods)
                {
                    if (!binding.OnlyWhenGameFocused || _isGameFocused())
                    {
                        var action = binding.ActionId;
                        Task.Run(() => HotkeyTriggered?.Invoke(this, action));
                    }
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static ModifierKeys GetCurrentModifiers()
    {
        var mods = ModifierKeys.None;
        if ((NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0)
            mods |= ModifierKeys.Control;
        if ((NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0)
            mods |= ModifierKeys.Shift;
        if ((NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0)
            mods |= ModifierKeys.Alt;
        return mods;
    }

    public void Dispose() => Stop();
}
