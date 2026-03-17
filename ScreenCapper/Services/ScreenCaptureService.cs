using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using WinForms = System.Windows.Forms;

namespace ScreenCapper.Services;

public sealed class ScreenCaptureService
{
    public string SaveCapture(Rectangle area, string outputFolder)
    {
        Directory.CreateDirectory(outputFolder);

        using var bitmap = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(area.Location, Point.Empty, area.Size);
        }

        var fileName = $"Capture_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.png";
        var fullPath = Path.Combine(outputFolder, fileName);
        bitmap.Save(fullPath, ImageFormat.Png);
        return fullPath;
    }

    public string SaveCurrentScreen(string outputFolder)
    {
        var cursorPosition = WinForms.Cursor.Position;
        var screenBounds = WinForms.Screen.FromPoint(cursorPosition).Bounds;
        return SaveCapture(screenBounds, outputFolder);
    }
}
