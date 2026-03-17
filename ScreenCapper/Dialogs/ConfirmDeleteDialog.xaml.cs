using System.Windows;
using ScreenCapper.Services;

namespace ScreenCapper.Dialogs;

public partial class ConfirmDeleteDialog : Window
{
    public ConfirmDeleteDialog(int fileCount, string totalSizeText)
    {
        InitializeComponent();
        WindowAppearanceService.ApplyDarkTitleBar(this);
        SummaryTextBlock.Text = $"Delete {fileCount} PNG file{(fileCount == 1 ? string.Empty : "s")}?";
        SizeValueTextBlock.Text = totalSizeText;
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
