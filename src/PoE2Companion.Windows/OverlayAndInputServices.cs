using System.Windows;
using System.Windows.Interop;

namespace PoE2Companion.Windows;

/// <summary>
/// Helpers for transparent, click-through, Alt+Tab-hidden WPF overlay windows and cursor positioning.
/// </summary>
public static class OverlayWindowHelper
{
    public static void ConfigureAsOverlay(Window window, bool clickThrough = false, bool noActivate = false)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        exStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_LAYERED;
        if (clickThrough)
            exStyle |= NativeMethods.WS_EX_TRANSPARENT;
        else
            exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;

        if (noActivate)
            exStyle |= NativeMethods.WS_EX_NOACTIVATE;

        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
    }

    public static void FocusGameWindow(IntPtr gameHwnd)
    {
        if (gameHwnd != IntPtr.Zero && NativeMethods.IsWindow(gameHwnd))
            NativeMethods.SetForegroundWindow(gameHwnd);
    }

    public static (int X, int Y) GetCursorScreenPosition()
    {
        return NativeMethods.GetCursorPos(out var pt)
            ? (pt.X, pt.Y)
            : (200, 200);
    }
}

/// <summary>
/// Single-action game helpers (copy hovered item via Ctrl+C with sequence-number polling,
/// paste regex, or send one chat command).
/// </summary>
public sealed class GameInputService
{
    public async Task<(string? Text, bool ClipboardChanged)> CopyHoveredItemTextAsync()
    {
        try
        {
            uint beforeSeq = NativeMethods.GetClipboardSequenceNumber();

            // Wait briefly so the hotkey key (e.g. 'D' in Ctrl+D) settles, and ensure Alt/Shift are released
            await Task.Delay(70);
            ReleaseIfHeld(NativeMethods.VK_MENU);
            ReleaseIfHeld(NativeMethods.VK_SHIFT);

            bool ctrlAlreadyDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0;
            if (!ctrlAlreadyDown)
                NativeMethods.keybd_event(NativeMethods.VK_CONTROL, 0, 0, UIntPtr.Zero);

            await Task.Delay(15);
            NativeMethods.keybd_event(NativeMethods.VK_C, 0, 0, UIntPtr.Zero);
            await Task.Delay(20);
            NativeMethods.keybd_event(NativeMethods.VK_C, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);

            if (!ctrlAlreadyDown)
                NativeMethods.keybd_event(NativeMethods.VK_CONTROL, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);

            // Poll GetClipboardSequenceNumber up to 450ms for PoE 2 to populate the clipboard
            bool changed = false;
            for (int i = 0; i < 18; i++)
            {
                await Task.Delay(25);
                if (NativeMethods.GetClipboardSequenceNumber() != beforeSeq)
                {
                    changed = true;
                    break;
                }
            }

            string? text = null;
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                if (Clipboard.ContainsText())
                    text = Clipboard.GetText();
            });

            return (text, changed);
        }
        catch
        {
            return (null, false);
        }
    }

    public async Task SendChatCommandAsync(string commandText)
    {
        if (string.IsNullOrWhiteSpace(commandText))
            return;

        await Application.Current.Dispatcher.InvokeAsync(() => Clipboard.SetText(commandText));
        await Task.Delay(30);
        SendKey(NativeMethods.VK_RETURN);
        await Task.Delay(40);
        SendChord(NativeMethods.VK_CONTROL, NativeMethods.VK_V);
        await Task.Delay(40);
        SendKey(NativeMethods.VK_RETURN);
    }

    public async Task PasteIntoGameSearchAsync(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return;

        await Application.Current.Dispatcher.InvokeAsync(() => Clipboard.SetText(pattern));
        await Task.Delay(30);
        SendChord(NativeMethods.VK_CONTROL, NativeMethods.VK_F);
        await Task.Delay(40);
        SendChord(NativeMethods.VK_CONTROL, NativeMethods.VK_V);
    }

    private static void ReleaseIfHeld(byte vk)
    {
        if ((NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0)
            NativeMethods.keybd_event(vk, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
    }

    private static void SendKey(byte vk)
    {
        NativeMethods.keybd_event(vk, 0, 0, UIntPtr.Zero);
        NativeMethods.keybd_event(vk, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
    }

    private static void SendChord(byte modVk, byte keyVk)
    {
        NativeMethods.keybd_event(modVk, 0, 0, UIntPtr.Zero);
        NativeMethods.keybd_event(keyVk, 0, 0, UIntPtr.Zero);
        NativeMethods.keybd_event(keyVk, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
        NativeMethods.keybd_event(modVk, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
    }
}
