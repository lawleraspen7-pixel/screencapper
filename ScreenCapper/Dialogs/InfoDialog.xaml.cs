using System.Windows;
using ScreenCapper.Services;

namespace ScreenCapper.Dialogs;

public partial class InfoDialog : Window
{
    public InfoDialog(string title, string message, string eyebrow = "NOTICE")
    {
        InitializeComponent();
        WindowAppearanceService.ApplyDarkTitleBar(this);
        Title = title;
        EyebrowTextBlock.Text = eyebrow;
        MessageTextBlock.Text = message;
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
