using System.Windows;
using ScreenCapper.Models;
using ScreenCapper.Services;

namespace ScreenCapper.Dialogs;

public partial class MoreOptionsDialog : Window
{
    public MoreOptionsDialog(
        HotkeyTriggerType instantTriggerType,
        uint instantModifiers,
        int instantVirtualKey,
        MouseHotkeyButton instantMouseButton)
    {
        InitializeComponent();
        WindowAppearanceService.ApplyDarkTitleBar(this);
        InstantTriggerType = instantTriggerType;
        InstantModifiers = instantModifiers;
        InstantVirtualKey = instantVirtualKey;
        InstantMouseButton = instantMouseButton;
        RefreshPreview();
    }

    public HotkeyTriggerType InstantTriggerType { get; private set; }

    public uint InstantModifiers { get; private set; }

    public int InstantVirtualKey { get; private set; }

    public MouseHotkeyButton InstantMouseButton { get; private set; }

    public bool TriggerCaptureNow { get; private set; }

    private void SetInstantHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new HotkeyDialog(InstantTriggerType, InstantModifiers, InstantVirtualKey, InstantMouseButton)
        {
            Owner = this
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        InstantTriggerType = dialog.SelectedTriggerType;
        InstantModifiers = dialog.SelectedModifiers;
        InstantVirtualKey = dialog.SelectedVirtualKey;
        InstantMouseButton = dialog.SelectedMouseButton;
        RefreshPreview();
        HintTextBlock.Text = "Instant snip hotkey updated.";
    }

    private void TakeScreenshotNowButton_Click(object sender, RoutedEventArgs e)
    {
        TriggerCaptureNow = true;
        DialogResult = true;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void RefreshPreview()
    {
        InstantHotkeyTextBlock.Text = HotkeyTextFormatter.Format(InstantTriggerType, InstantModifiers, InstantVirtualKey, InstantMouseButton);
    }
}
