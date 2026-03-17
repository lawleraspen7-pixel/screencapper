using System.Drawing;
using System.Windows.Forms;

namespace ScreenCapper.Forms;

public sealed class SnipOverlayForm : Form
{
    private Point? _dragStart;
    private Point _dragCurrent;

    public SnipOverlayForm()
    {
        DoubleBuffered = true;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = SystemInformation.VirtualScreen;
        BackColor = Color.Black;
        Opacity = 0.25;
        Cursor = Cursors.Cross;
    }

    public Rectangle? SelectedRegion { get; private set; }

    protected override CreateParams CreateParams
    {
        get
        {
            var createParams = base.CreateParams;
            createParams.ExStyle |= 0x80;
            return createParams;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragStart = e.Location;
        _dragCurrent = e.Location;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragStart is null)
        {
            return;
        }

        _dragCurrent = e.Location;
        Invalidate();
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragStart is null || e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragCurrent = e.Location;
        var rect = NormalizeRectangle(_dragStart.Value, _dragCurrent);
        if (rect.Width < 2 || rect.Height < 2)
        {
            _dragStart = null;
            Invalidate();
            base.OnMouseUp(e);
            return;
        }

        SelectedRegion = new Rectangle(Left + rect.X, Top + rect.Y, rect.Width, rect.Height);
        DialogResult = DialogResult.OK;
        Close();
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        if (_dragStart is null)
        {
            return;
        }

        var rect = NormalizeRectangle(_dragStart.Value, _dragCurrent);
        using var fillBrush = new SolidBrush(Color.FromArgb(55, 109, 247, 193));
        using var borderPen = new Pen(Color.FromArgb(240, 109, 247, 193), 2);

        e.Graphics.FillRectangle(fillBrush, rect);
        e.Graphics.DrawRectangle(borderPen, rect);
    }

    private static Rectangle NormalizeRectangle(Point start, Point end)
    {
        var x = Math.Min(start.X, end.X);
        var y = Math.Min(start.Y, end.Y);
        var width = Math.Abs(end.X - start.X);
        var height = Math.Abs(end.Y - start.Y);
        return new Rectangle(x, y, width, height);
    }
}
