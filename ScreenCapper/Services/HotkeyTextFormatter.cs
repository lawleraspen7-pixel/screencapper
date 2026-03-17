using System.Windows.Input;
using ScreenCapper.Models;

namespace ScreenCapper.Services;

public static class HotkeyTextFormatter
{
    public static string Format(HotkeyTriggerType triggerType, uint modifiersValue, int virtualKey, MouseHotkeyButton mouseButton)
    {
        var modifiers = (GlobalHotkeyModifiers)modifiersValue;
        var parts = new List<string>();

        if (modifiers.HasFlag(GlobalHotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (modifiers.HasFlag(GlobalHotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (modifiers.HasFlag(GlobalHotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (modifiers.HasFlag(GlobalHotkeyModifiers.Windows))
        {
            parts.Add("Win");
        }

        parts.Add(triggerType == HotkeyTriggerType.Mouse
            ? FormatMouseButton(mouseButton)
            : FormatKeyboardKey(virtualKey));

        return string.Join(" + ", parts);
    }

    private static string FormatKeyboardKey(int virtualKey)
    {
        var key = KeyInterop.KeyFromVirtualKey(virtualKey);
        return key is >= Key.D0 and <= Key.D9
            ? ((char)('0' + (key - Key.D0))).ToString()
            : key.ToString();
    }

    private static string FormatMouseButton(MouseHotkeyButton mouseButton)
    {
        return mouseButton switch
        {
            MouseHotkeyButton.Middle => "Middle Mouse",
            MouseHotkeyButton.XButton1 => "Mouse 4",
            MouseHotkeyButton.XButton2 => "Mouse 5",
            _ => "Mouse"
        };
    }
}
