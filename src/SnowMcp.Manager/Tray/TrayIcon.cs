using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using SnowMcp.Manager.Core;
using Forms = System.Windows.Forms;

namespace SnowMcp.Manager.Tray;

/// <summary>Notification-area icon (spec manager-shell): double-click opens, the menu holds "Open" and "Exit".</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon = new();
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly Icon _glyph;

    public TrayIcon()
    {
        _menu.Items.Add(TrayText.Open, null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
        _menu.Items.Add(TrayText.Exit, null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
        _glyph = CreateIcon(32);
        _icon.Icon = _glyph;
        _icon.Text = TrayText.Tooltip.Length > 63 ? TrayText.Tooltip[..63] : TrayText.Tooltip;
        _icon.ContextMenuStrip = _menu;
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
            }
        };
        _icon.Visible = true;
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? ExitRequested;

    /// <summary>The app glyph: a petrol rounded square with a mint snow star.</summary>
    public static Icon CreateIcon(int size)
    {
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            var s = size / 24f;
            using (var bg = new SolidBrush(Color.FromArgb(0x0B, 0x6E, 0x8A)))
            using (var path = Rounded(1 * s, 1 * s, 22 * s, 22 * s, 5 * s))
            {
                g.FillPath(bg, path);
            }

            using var pen = new Pen(Color.FromArgb(0x7F, 0xE3, 0xD0), 2f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var c = 12 * s;
            var r = 6.5f * s;
            for (var i = 0; i < 3; i++)
            {
                var a = Math.PI / 3 * i + Math.PI / 2;
                var dx = (float)(Math.Cos(a) * r);
                var dy = (float)(Math.Sin(a) * r);
                g.DrawLine(pen, c - dx, c - dy, c + dx, c + dy);
            }
        }

        return Icon.FromHandle(bmp.GetHicon());
    }

    public static BitmapSource WindowIcon()
    {
        var icon = CreateIcon(32);
        try
        {
            return Imaging.CreateBitmapSourceFromHIcon(icon.Handle, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }
        finally
        {
            DestroyIcon(icon.Handle);
            icon.Dispose();
        }
    }

    private static GraphicsPath Rounded(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        p.AddArc(x, y, 2 * r, 2 * r, 180, 90);
        p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
        p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90);
        p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
        p.CloseFigure();
        return p;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        DestroyIcon(_glyph.Handle);
        _glyph.Dispose();
    }
}
