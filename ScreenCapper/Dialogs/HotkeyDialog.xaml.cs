using System.Windows;
using System.Windows.Input;
using ScreenCapper.Models;
using ScreenCapper.Services;

namespace ScreenCapper.Dialogs;

public partial class HotkeyDialog : Window
{
    private bool _isRecording;

    public HotkeyDialog(uint currentModifiers, int currentVirtualKey)
        : this(HotkeyTriggerType.Keyboard, currentModifiers, currentVirtualKey, MouseHotkeyButton.None)
    {
    }

    public HotkeyDialog(HotkeyTriggerType currentTriggerType, uint currentModifiers, int currentVirtualKey, MouseHotkeyButton currentMouseButton)
    {
        InitializeComponent();
        WindowAppearanceService.ApplyDarkTitleBar(this);
        SelectedTriggerType = currentTriggerType;
        SelectedModifiers = currentModifiers;
        SelectedVirtualKey = currentVirtualKey;
        SelectedMouseButton = currentMouseButton;
        UpdatePreview();
    }

    public HotkeyTriggerType SelectedTriggerType { get; private set; }

    public uint SelectedModifiers { get; private set; }

    public int SelectedVirtualKey { get; private set; }

    public MouseHotkeyButton SelectedMouseButton { get; private set; }

    private void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        BeginRecording();
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            return;
        }

        if (!_isRecording)
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (IsModifierKey(key))
        {
            return;
        }

        SelectedTriggerType = HotkeyTriggerType.Keyboard;
        SelectedModifiers = ToNativeModifiers(Keyboard.Modifiers);
        SelectedVirtualKey = KeyInterop.VirtualKeyFromKey(key);
        SelectedMouseButton = MouseHotkeyButton.None;
        CompleteRecording();
        e.Handled = true;
    }

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isRecording)
        {
            return;
        }

        var mouseButton = e.ChangedButton switch
        {
            MouseButton.Middle => MouseHotkeyButton.Middle,
            MouseButton.XButton1 => MouseHotkeyButton.XButton1,
            MouseButton.XButton2 => MouseHotkeyButton.XButton2,
            _ => MouseHotkeyButton.None
        };

        if (mouseButton == MouseHotkeyButton.None)
        {
            return;
        }

        SetMouseSelection(mouseButton);
        e.Handled = true;
    }

    private void MiddleMouseButton_Click(object sender, RoutedEventArgs e)
    {
        SetMouseSelection(MouseHotkeyButton.Middle);
    }

    private void Mouse4Button_Click(object sender, RoutedEventArgs e)
    {
        SetMouseSelection(MouseHotkeyButton.XButton1);
    }

    private void Mouse5Button_Click(object sender, RoutedEventArgs e)
    {
        SetMouseSelection(MouseHotkeyButton.XButton2);
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void BeginRecording()
    {
        _isRecording = true;
        CaptureTextBlock.Text = "Recording...";
        HintTextBlock.Text = "Press a key or use a supported mouse button now.";
        RecordButton.Focus();
    }

    private void CompleteRecording()
    {
        _isRecording = false;
        UpdatePreview();
        DialogResult = true;
    }

    private void UpdatePreview()
    {
        CaptureTextBlock.Text = HotkeyTextFormatter.Format(SelectedTriggerType, SelectedModifiers, SelectedVirtualKey, SelectedMouseButton);
        HintTextBlock.Text = "Press Esc to cancel.";
    }

    private static bool IsModifierKey(Key key)
    {
        return key is Key.LeftAlt or Key.RightAlt
            or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin;
    }

    private static uint ToNativeModifiers(ModifierKeys keys)
    {
        var value = GlobalHotkeyModifiers.None;

        if (keys.HasFlag(ModifierKeys.Control))
        {
            value |= GlobalHotkeyModifiers.Control;
        }

        if (keys.HasFlag(ModifierKeys.Shift))
        {
            value |= GlobalHotkeyModifiers.Shift;
        }

        if (keys.HasFlag(ModifierKeys.Alt))
        {
            value |= GlobalHotkeyModifiers.Alt;
        }

        if (keys.HasFlag(ModifierKeys.Windows))
        {
            value |= GlobalHotkeyModifiers.Windows;
        }

        return (uint)value;
    }

    private void SetMouseSelection(MouseHotkeyButton mouseButton)
    {
        SelectedTriggerType = HotkeyTriggerType.Mouse;
        SelectedModifiers = ToNativeModifiers(Keyboard.Modifiers);
        SelectedVirtualKey = 0;
        SelectedMouseButton = mouseButton;
        CompleteRecording();
    }
}
