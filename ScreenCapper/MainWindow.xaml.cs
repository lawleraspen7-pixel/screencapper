using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ScreenCapper.Dialogs;
using ScreenCapper.Forms;
using ScreenCapper.Models;
using ScreenCapper.Services;
using WinForms = System.Windows.Forms;

namespace ScreenCapper;

public partial class MainWindow : Window
{
    private enum HotkeyEditTarget
    {
        None,
        Main,
        Instant
    }

    private const int HotkeyId = 0x4501;
    private const int InstantHotkeyId = 0x4502;
    private const int WmHotkey = 0x0312;

    private readonly SettingsService _settingsService = new();
    private readonly ScreenCaptureService _screenCaptureService = new();
    private readonly MouseHotkeyHook _mouseHotkeyHook = new();
    private readonly DispatcherTimer _hoverInfoTimer;
    private DateTime _lastCaptureTriggerUtc = DateTime.MinValue;
    private DateTime _suppressCaptureUntilUtc = DateTime.MinValue;
    private CaptureSettings _settings = null!;
    private HwndSource? _hwndSource;
    private bool _captureInProgress;
    private HotkeyEditTarget _hotkeyEditTarget = HotkeyEditTarget.None;
    private FrameworkElement? _pendingHoverTarget;
    private readonly Dictionary<string, string> _hoverInfoByTargetName = new();

    public MainWindow()
    {
        InitializeComponent();
        ApplyWindowIcon();
        WindowAppearanceService.ApplyDarkTitleBar(this);
        _hoverInfoTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(300)
        };
        _hoverInfoTimer.Tick += HoverInfoTimer_Tick;
        _settings = _settingsService.Load();
        RefreshUiFromSettings();
        _mouseHotkeyHook.HotkeyPressed += MouseHotkeyHook_HotkeyPressed;

        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _hwndSource = (HwndSource)PresentationSource.FromVisual(this)!;
        _hwndSource.AddHook(WndProc);
        RegisterConfiguredHotkey();
    }

    private void ApplyWindowIcon()
    {
        var resourceUri = new Uri("pack://application:,,,/Assets/ScreenCapperIcon.png", UriKind.Absolute);
        var streamInfo = System.Windows.Application.GetResourceStream(resourceUri);
        if (streamInfo?.Stream is null)
        {
            return;
        }

        using var stream = streamInfo.Stream;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();

        Icon = bitmap;
        TitleBarIconImage.Source = bitmap;
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        UnregisterHotkey();
        _mouseHotkeyHook.Dispose();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        SystemCommands.MinimizeWindow(this);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        SystemCommands.CloseWindow(this);
    }

    private void BrowseFolderButton_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new WinForms.FolderBrowserDialog
        {
            Description = "Choose where screenshots should be saved.",
            UseDescriptionForTitle = true,
            InitialDirectory = Directory.Exists(_settings.OutputFolder)
                ? _settings.OutputFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };

        if (dialog.ShowDialog() != WinForms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        _settings.OutputFolder = dialog.SelectedPath;
        SaveSettings();
        RefreshUiFromSettings();
        SetStatus($"Save folder updated to {_settings.OutputFolder}");
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        HideHoverInfoPopup();
        Directory.CreateDirectory(_settings.OutputFolder);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = _settings.OutputFolder,
            UseShellExecute = true
        });
    }

    private void CopyFolderContentsButton_Click(object sender, RoutedEventArgs e)
    {
        HideHoverInfoPopup();
        var files = GetCaptureFiles();
        if (files.Length == 0)
        {
            SetStatus("Nothing to copy yet.");
            return;
        }

        using var dialog = new WinForms.FolderBrowserDialog
        {
            Description = "Choose where the current screenshots should be copied.",
            UseDescriptionForTitle = true,
            InitialDirectory = _settings.OutputFolder
        };

        if (dialog.ShowDialog() != WinForms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            return;
        }

        Directory.CreateDirectory(dialog.SelectedPath);

        var copiedCount = 0;
        foreach (var file in files)
        {
            var destinationPath = Path.Combine(dialog.SelectedPath, Path.GetFileName(file));
            File.Copy(file, destinationPath, overwrite: true);
            copiedCount++;
        }

        RefreshFolderTooltips();
        HideHoverInfoPopup();
        SetStatus($"Copied {copiedCount} screenshot{(copiedCount == 1 ? string.Empty : "s")}.");
    }

    private void ClearFolderContentsButton_Click(object sender, RoutedEventArgs e)
    {
        HideHoverInfoPopup();
        var files = GetCaptureFiles();
        if (files.Length == 0)
        {
            SetStatus("The folder is already empty.");
            return;
        }

        var totalBytes = files
            .Select(path => new FileInfo(path))
            .Sum(info => info.Exists ? info.Length : 0L);
        var sizeText = FormatSize(totalBytes);

        var dialog = new ConfirmDeleteDialog(files.Length, sizeText)
        {
            Owner = this
        };
        var result = dialog.ShowDialog();

        if (result != true)
        {
            return;
        }

        foreach (var file in files)
        {
            File.Delete(file);
        }

        RefreshFolderTooltips();
        HideHoverInfoPopup();
        SetStatus($"Cleared {files.Length} screenshot{(files.Length == 1 ? string.Empty : "s")}.");
    }

    private void SetHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        BeginInlineHotkeyRecording(HotkeyEditTarget.Main);
    }

    private void SetInstantHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        BeginInlineHotkeyRecording(HotkeyEditTarget.Instant);
    }

    private async Task StartCaptureAsync(bool useAutoCapture = false)
    {
        if (_captureInProgress || !CanTriggerCapture())
        {
            return;
        }

        _lastCaptureTriggerUtc = DateTime.UtcNow;
        _captureInProgress = true;
        var wasVisible = IsVisible && WindowState != WindowState.Minimized;

        try
        {
            Directory.CreateDirectory(_settings.OutputFolder);

            if (wasVisible)
            {
                Hide();
                await Task.Delay(120);
            }

            string savedPath;

            if (useAutoCapture)
            {
                await Task.Delay(70);
                savedPath = _screenCaptureService.SaveCurrentScreen(_settings.OutputFolder);
            }
            else
            {
                using var overlay = new SnipOverlayForm();
                var result = overlay.ShowDialog();
                if (result != WinForms.DialogResult.OK || overlay.SelectedRegion is null)
                {
                    SetStatus("Capture cancelled.");
                    return;
                }

                await Task.Delay(120);
                savedPath = _screenCaptureService.SaveCapture(overlay.SelectedRegion.Value, _settings.OutputFolder);
            }

            RefreshFolderTooltips();
            SetStatus($"Saved {Path.GetFileName(savedPath)}");
        }
        catch (Exception ex)
        {
            SetStatus($"Capture failed: {ex.Message}");
        }
        finally
        {
            if (wasVisible)
            {
                Show();
                WindowState = WindowState.Normal;
                Activate();
            }

            _captureInProgress = false;
        }
    }

    private void RegisterConfiguredHotkey()
    {
        if (_hwndSource is null)
        {
            return;
        }

        UnregisterHotkey();
        _mouseHotkeyHook.Stop();

        if (_settings.HotkeyTriggerType == HotkeyTriggerType.Mouse)
        {
            _mouseHotkeyHook.Start();
        }
        else if (!RegisterHotKey(
                     _hwndSource.Handle,
                     HotkeyId,
                     _settings.HotkeyModifiers,
                     (uint)_settings.HotkeyVirtualKey))
        {
            SetStatus("Your manual hotkey is busy in another app. Choose a different one.");
            return;
        }

        if (_settings.InstantHotkeyTriggerType == HotkeyTriggerType.Mouse)
        {
            _mouseHotkeyHook.Start();
        }
        else if (!RegisterHotKey(
                     _hwndSource.Handle,
                     InstantHotkeyId,
                     _settings.InstantHotkeyModifiers,
                     (uint)_settings.InstantHotkeyVirtualKey))
        {
            SetStatus("Your auto hotkey is busy in another app. Choose a different one.");
            return;
        }

        SetStatus($"Ready. Press {HotkeyTextFormatter.Format(_settings.HotkeyTriggerType, _settings.HotkeyModifiers, _settings.HotkeyVirtualKey, _settings.MouseHotkeyButton)} to capture.");
    }

    private void UnregisterHotkey()
    {
        if (_hwndSource is not null)
        {
            UnregisterHotKey(_hwndSource.Handle, HotkeyId);
            UnregisterHotKey(_hwndSource.Handle, InstantHotkeyId);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && (wParam.ToInt32() == HotkeyId || wParam.ToInt32() == InstantHotkeyId))
        {
            handled = true;
            _ = StartCaptureAsync(wParam.ToInt32() == InstantHotkeyId);
        }

        return IntPtr.Zero;
    }

    private void RefreshUiFromSettings()
    {
        var hotkeyText = HotkeyTextFormatter.Format(_settings.HotkeyTriggerType, _settings.HotkeyModifiers, _settings.HotkeyVirtualKey, _settings.MouseHotkeyButton);
        HotkeyTextBlock.Text = hotkeyText;
        InstantHotkeyTextBlock.Text = HotkeyTextFormatter.Format(
            _settings.InstantHotkeyTriggerType,
            _settings.InstantHotkeyModifiers,
            _settings.InstantHotkeyVirtualKey,
            _settings.InstantMouseHotkeyButton);
        RefreshFolderTooltips();
        RefreshHotkeyRecordingUi();
    }

    private void BeginInlineHotkeyRecording(HotkeyEditTarget target)
    {
        HideHoverInfoPopup();
        _hotkeyEditTarget = target;
        UnregisterHotkey();
        _mouseHotkeyHook.Stop();
        RefreshHotkeyRecordingUi();
        Activate();
    }

    private void CancelInlineHotkeyRecording()
    {
        _hotkeyEditTarget = HotkeyEditTarget.None;
        RefreshHotkeyRecordingUi();
        RegisterConfiguredHotkey();
    }

    private void RefreshHotkeyRecordingUi()
    {
        if (_hotkeyEditTarget == HotkeyEditTarget.None)
        {
            SetInstantHotkeyButton.IsEnabled = true;
            SetHotkeyButton.IsEnabled = true;
            HotkeyRecordingHintTextBlock.Visibility = Visibility.Collapsed;
            HotkeyTextBlock.Text = HotkeyTextFormatter.Format(_settings.HotkeyTriggerType, _settings.HotkeyModifiers, _settings.HotkeyVirtualKey, _settings.MouseHotkeyButton);
            InstantHotkeyTextBlock.Text = HotkeyTextFormatter.Format(
                _settings.InstantHotkeyTriggerType,
                _settings.InstantHotkeyModifiers,
                _settings.InstantHotkeyVirtualKey,
                _settings.InstantMouseHotkeyButton);
            return;
        }

        SetHotkeyButton.IsEnabled = _hotkeyEditTarget == HotkeyEditTarget.Main;
        SetInstantHotkeyButton.IsEnabled = _hotkeyEditTarget == HotkeyEditTarget.Instant;
        HotkeyTextBlock.Text = _hotkeyEditTarget == HotkeyEditTarget.Main
            ? "Press Key Or Mouse"
            : HotkeyTextFormatter.Format(_settings.HotkeyTriggerType, _settings.HotkeyModifiers, _settings.HotkeyVirtualKey, _settings.MouseHotkeyButton);
        InstantHotkeyTextBlock.Text = _hotkeyEditTarget == HotkeyEditTarget.Instant
            ? "Press Key Or Mouse"
            : HotkeyTextFormatter.Format(
                _settings.InstantHotkeyTriggerType,
                _settings.InstantHotkeyModifiers,
                _settings.InstantHotkeyVirtualKey,
                _settings.InstantMouseHotkeyButton);
        HotkeyRecordingHintTextBlock.Text = _hotkeyEditTarget == HotkeyEditTarget.Main
            ? "Recording manual hotkey. Press a key or use Middle Mouse, Mouse 4, or Mouse 5. Press Esc to cancel."
            : "Recording auto hotkey. Press a key or use Middle Mouse, Mouse 4, or Mouse 5. Press Esc to cancel.";
        HotkeyRecordingHintTextBlock.Visibility = Visibility.Visible;
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_hotkeyEditTarget == HotkeyEditTarget.None)
        {
            return;
        }

        if (e.Key == System.Windows.Input.Key.Escape)
        {
            CancelInlineHotkeyRecording();
            e.Handled = true;
            return;
        }

        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        if (IsModifierKey(key))
        {
            return;
        }

        ApplyRecordedHotkey(
            HotkeyTriggerType.Keyboard,
            ToNativeModifiers(System.Windows.Input.Keyboard.Modifiers),
            System.Windows.Input.KeyInterop.VirtualKeyFromKey(key),
            MouseHotkeyButton.None);
        e.Handled = true;
    }

    private void Window_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_hotkeyEditTarget == HotkeyEditTarget.None)
        {
            return;
        }

        var mouseButton = e.ChangedButton switch
        {
            System.Windows.Input.MouseButton.Middle => MouseHotkeyButton.Middle,
            System.Windows.Input.MouseButton.XButton1 => MouseHotkeyButton.XButton1,
            System.Windows.Input.MouseButton.XButton2 => MouseHotkeyButton.XButton2,
            _ => MouseHotkeyButton.None
        };

        if (mouseButton == MouseHotkeyButton.None)
        {
            return;
        }

        ApplyRecordedHotkey(
            HotkeyTriggerType.Mouse,
            ToNativeModifiers(System.Windows.Input.Keyboard.Modifiers),
            0,
            mouseButton);
        e.Handled = true;
    }

    private void ApplyRecordedHotkey(
        HotkeyTriggerType triggerType,
        uint modifiers,
        int virtualKey,
        MouseHotkeyButton mouseButton)
    {
        var target = _hotkeyEditTarget;
        if (target == HotkeyEditTarget.None)
        {
            return;
        }

        var conflicts = target == HotkeyEditTarget.Main
            ? !IsDifferentHotkey(
                triggerType,
                modifiers,
                virtualKey,
                mouseButton,
                _settings.InstantHotkeyTriggerType,
                _settings.InstantHotkeyModifiers,
                _settings.InstantHotkeyVirtualKey,
                _settings.InstantMouseHotkeyButton)
            : !IsDifferentHotkey(
                _settings.HotkeyTriggerType,
                _settings.HotkeyModifiers,
                _settings.HotkeyVirtualKey,
                _settings.MouseHotkeyButton,
                triggerType,
                modifiers,
                virtualKey,
                mouseButton);

        if (conflicts)
        {
            var dialog = new InfoDialog(
                "Hotkey Conflict",
                target == HotkeyEditTarget.Main
                    ? "The manual hotkey must be different from the auto hotkey."
                    : "The auto hotkey must be different from the manual hotkey.",
                "HOTKEY CONFLICT")
            {
                Owner = this
            };
            dialog.ShowDialog();
            CancelInlineHotkeyRecording();
            return;
        }

        if (target == HotkeyEditTarget.Main)
        {
            _settings.HotkeyTriggerType = triggerType;
            _settings.HotkeyModifiers = modifiers;
            _settings.HotkeyVirtualKey = virtualKey;
            _settings.MouseHotkeyButton = mouseButton;
        }
        else
        {
            _settings.InstantHotkeyTriggerType = triggerType;
            _settings.InstantHotkeyModifiers = modifiers;
            _settings.InstantHotkeyVirtualKey = virtualKey;
            _settings.InstantMouseHotkeyButton = mouseButton;
        }

        _hotkeyEditTarget = HotkeyEditTarget.None;
        _suppressCaptureUntilUtc = DateTime.UtcNow.AddMilliseconds(1100);
        _lastCaptureTriggerUtc = DateTime.UtcNow;
        SaveSettings();
        RefreshUiFromSettings();
        RegisterConfiguredHotkey();
    }

    private void MouseHotkeyHook_HotkeyPressed(MouseHotkeyButton button, uint modifiers)
    {
        var isManual = MatchesMouseHotkey(
            _settings.HotkeyTriggerType,
            _settings.HotkeyModifiers,
            _settings.MouseHotkeyButton,
            button,
            modifiers);
        var isAuto = MatchesMouseHotkey(
            _settings.InstantHotkeyTriggerType,
            _settings.InstantHotkeyModifiers,
            _settings.InstantMouseHotkeyButton,
            button,
            modifiers);

        if (!isManual && !isAuto)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() => _ = StartCaptureAsync(isAuto)));
    }

    private void SaveSettings()
    {
        _settingsService.Save(_settings);
    }

    private void RefreshFolderTooltips()
    {
        var files = GetCaptureFiles();
        var fileCount = files.Length;
        var totalBytes = files
            .Select(path => new FileInfo(path))
            .Sum(info => info.Exists ? info.Length : 0L);
        var sizeText = FormatSize(totalBytes);

        _hoverInfoByTargetName[nameof(HotkeyInfoBadge)] =
            "Manual lets you drag and select the screenshot area. Auto instantly saves the screen under your cursor.";
        _hoverInfoByTargetName[nameof(ChooseFolderButton)] = $"Folder location\n{_settings.OutputFolder}";
        _hoverInfoByTargetName[nameof(CopyContentsButton)] = fileCount == 0
            ? $"Copy Contents\nNo PNG files found in:\n{_settings.OutputFolder}"
            : $"Copy Contents\n{fileCount} file{(fileCount == 1 ? string.Empty : "s")}\nTotal size: {sizeText}";
        _hoverInfoByTargetName[nameof(ClearContentsButton)] = fileCount == 0
            ? "Clear Contents\nFolder is already empty."
            : "Clear Contents\nDeletes all PNG files in folder.";
    }

    private void HoverInfoTarget_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is not FrameworkElement target)
        {
            return;
        }

        _pendingHoverTarget = target;
        _hoverInfoTimer.Stop();
        _hoverInfoTimer.Start();
    }

    private void HoverInfoTarget_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is not FrameworkElement target)
        {
            return;
        }

        if (_pendingHoverTarget == target)
        {
            _pendingHoverTarget = null;
            _hoverInfoTimer.Stop();
        }

        if (Equals(HoverInfoPopup.PlacementTarget, target))
        {
            HideHoverInfoPopup();
        }
    }

    private void HoverInfoTimer_Tick(object? sender, EventArgs e)
    {
        _hoverInfoTimer.Stop();

        if (_pendingHoverTarget is null)
        {
            return;
        }

        if (!_hoverInfoByTargetName.TryGetValue(_pendingHoverTarget.Name, out var message))
        {
            return;
        }

        HoverInfoTextBlock.Text = message;
        HoverInfoPopup.PlacementTarget = _pendingHoverTarget;
        HoverInfoPopup.IsOpen = true;
    }

    private void HoverInfoPopup_Opened(object sender, EventArgs e)
    {
        HoverInfoPopupBorder.Opacity = 0;
        var animation = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(45))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        HoverInfoPopupBorder.BeginAnimation(OpacityProperty, animation);
    }

    private void HideHoverInfoPopup()
    {
        _hoverInfoTimer.Stop();
        _pendingHoverTarget = null;
        HoverInfoPopup.IsOpen = false;
        HoverInfoPopupBorder.BeginAnimation(OpacityProperty, null);
        HoverInfoPopupBorder.Opacity = 1;
    }

    private string[] GetCaptureFiles()
    {
        if (!Directory.Exists(_settings.OutputFolder))
        {
            return Array.Empty<string>();
        }

        return Directory.GetFiles(_settings.OutputFolder, "*.png", SearchOption.TopDirectoryOnly);
    }

    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unitIndex = 0;

        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return unitIndex == 0 ? $"{value:0} {units[unitIndex]}" : $"{value:0.#} {units[unitIndex]}";
    }

    private static bool MatchesMouseHotkey(
        HotkeyTriggerType triggerType,
        uint configuredModifiers,
        MouseHotkeyButton configuredButton,
        MouseHotkeyButton incomingButton,
        uint incomingModifiers)
    {
        return triggerType == HotkeyTriggerType.Mouse
            && configuredButton == incomingButton
            && configuredModifiers == incomingModifiers;
    }

    private static bool IsDifferentHotkey(
        HotkeyTriggerType firstType,
        uint firstModifiers,
        int firstVirtualKey,
        MouseHotkeyButton firstMouseButton,
        HotkeyTriggerType secondType,
        uint secondModifiers,
        int secondVirtualKey,
        MouseHotkeyButton secondMouseButton)
    {
        return firstType != secondType
            || firstModifiers != secondModifiers
            || firstVirtualKey != secondVirtualKey
            || firstMouseButton != secondMouseButton;
    }

    private static bool IsModifierKey(System.Windows.Input.Key key)
    {
        return key is System.Windows.Input.Key.LeftAlt or System.Windows.Input.Key.RightAlt
            or System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl
            or System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift
            or System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin;
    }

    private static uint ToNativeModifiers(System.Windows.Input.ModifierKeys keys)
    {
        var value = GlobalHotkeyModifiers.None;

        if (keys.HasFlag(System.Windows.Input.ModifierKeys.Control))
        {
            value |= GlobalHotkeyModifiers.Control;
        }

        if (keys.HasFlag(System.Windows.Input.ModifierKeys.Shift))
        {
            value |= GlobalHotkeyModifiers.Shift;
        }

        if (keys.HasFlag(System.Windows.Input.ModifierKeys.Alt))
        {
            value |= GlobalHotkeyModifiers.Alt;
        }

        if (keys.HasFlag(System.Windows.Input.ModifierKeys.Windows))
        {
            value |= GlobalHotkeyModifiers.Windows;
        }

        return (uint)value;
    }

    private void SetStatus(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            StatusBorder.Visibility = Visibility.Collapsed;
            StatusTextBlock.Text = string.Empty;
            return;
        }

        StatusTextBlock.Text = message;
        StatusBorder.Visibility = Visibility.Visible;

        var lowerMessage = message.ToLowerInvariant();
        if (lowerMessage.Contains("failed") || lowerMessage.Contains("busy in another app"))
        {
            StatusBorder.Background = (System.Windows.Media.Brush)FindResource("DangerSoftBrush");
            StatusBorder.BorderBrush = (System.Windows.Media.Brush)FindResource("DangerBrush");
            StatusTextBlock.Foreground = (System.Windows.Media.Brush)FindResource("BodyBrush");
            return;
        }

        if (lowerMessage.Contains("nothing to copy")
            || lowerMessage.Contains("already empty")
            || lowerMessage.Contains("cancelled"))
        {
            StatusBorder.Background = (System.Windows.Media.Brush)FindResource("InfoSoftBrush");
            StatusBorder.BorderBrush = (System.Windows.Media.Brush)FindResource("InfoBrush");
            StatusTextBlock.Foreground = (System.Windows.Media.Brush)FindResource("BodyBrush");
            return;
        }

        StatusBorder.Background = (System.Windows.Media.Brush)FindResource("SurfaceBrush");
        StatusBorder.BorderBrush = (System.Windows.Media.Brush)FindResource("AccentSoftBrush");
        StatusTextBlock.Foreground = (System.Windows.Media.Brush)FindResource("BodyBrush");
    }

    private bool CanTriggerCapture()
    {
        var now = DateTime.UtcNow;
        return now >= _suppressCaptureUntilUtc
            && now - _lastCaptureTriggerUtc > TimeSpan.FromMilliseconds(900);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
