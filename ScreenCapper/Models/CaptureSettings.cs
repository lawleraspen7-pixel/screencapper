namespace ScreenCapper.Models;

public sealed class CaptureSettings
{
    public string OutputFolder { get; set; } = string.Empty;

    public HotkeyTriggerType HotkeyTriggerType { get; set; } = HotkeyTriggerType.Keyboard;

    public uint HotkeyModifiers { get; set; } = (uint)(GlobalHotkeyModifiers.Control | GlobalHotkeyModifiers.Shift);

    public int HotkeyVirtualKey { get; set; } = 0x53;

    public MouseHotkeyButton MouseHotkeyButton { get; set; } = MouseHotkeyButton.None;

    public HotkeyTriggerType InstantHotkeyTriggerType { get; set; } = HotkeyTriggerType.Keyboard;

    public uint InstantHotkeyModifiers { get; set; } = (uint)(GlobalHotkeyModifiers.Control | GlobalHotkeyModifiers.Alt);

    public int InstantHotkeyVirtualKey { get; set; } = 0x58;

    public MouseHotkeyButton InstantMouseHotkeyButton { get; set; } = MouseHotkeyButton.None;
}
