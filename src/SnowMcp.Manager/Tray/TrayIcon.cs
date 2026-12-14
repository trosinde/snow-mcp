using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.ViewModels;
using Forms = System.Windows.Forms;

namespace SnowMcp.Manager.Tray;

/// <summary>Tray icon states, the same in every MCP server of the family.</summary>
public enum TrayState
{
    /// <summary>Signed in or idle, nothing waiting.</summary>
    Running,

    /// <summary>Approval window open or the sign-in waits for a confirmation (yellow dot).</summary>
    Attention,

    /// <summary>No instance set up or Edge not found (red dot).</summary>
    Error,

    /// <summary>All server instances stopped (grey with pause bars).</summary>
    Stopped,
}

/// <summary>Notification-area icon (spec manager-shell): a click shows the menu, a double-click opens the main window.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon = new();
    private Icon? _current;

    public TrayIcon()
    {
        _icon.Text = TrayViewModel.AppName;
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button is Forms.MouseButtons.Right or Forms.MouseButtons.Left)
            {
                MenuRequested?.Invoke(this, EventArgs.Empty);
            }
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
            }
        };
        _icon.BalloonTipClicked += (_, _) => BalloonClicked?.Invoke(this, EventArgs.Empty);
        SetStatus(TrayState.Running, TrayViewModel.AppName);
        _icon.Visible = true;
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? MenuRequested;

    public event EventHandler? BalloonClicked;

    /// <summary>Stopped wins, then the worst level, then open approvals.</summary>
    public static TrayState StateOf(TrayViewModel tray) =>
        tray.IsStopped ? TrayState.Stopped
        : tray.OverallLevel == StatusLevel.Error ? TrayState.Error
        : tray.OverallLevel == StatusLevel.Warning ? TrayState.Attention
        : TrayState.Running;

    public void SetStatus(TrayState state, string tooltip)
    {
        var old = _current;
        _current = CreateIcon(state, 32);
        _icon.Icon = _current;
        _icon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        if (old is not null)
        {
            DestroyIcon(old.Handle);
            old.Dispose();
        }
    }

    public void ShowBalloon(string title, string text, bool warning) =>
        _icon.ShowBalloonTip(8000, title, text, warning ? Forms.ToolTipIcon.Warning : Forms.ToolTipIcon.Info);

    /// <summary>
    /// The app glyph: a petrol rounded square with a mint snow star; a status dot (yellow, red) top right, or grey with a
    /// smaller star and pause bars when stopped.
    /// </summary>
    public static Icon CreateIcon(TrayState state, int size)
    {
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            var s = size / 24f;
            var stopped = state == TrayState.Stopped;
            using (var bg = new SolidBrush(stopped ? Color.FromArgb(0x8A, 0x8A, 0x8A) : Color.FromArgb(0x0B, 0x6E, 0x8A)))
            using (var path = Rounded(1 * s, 1 * s, 22 * s, 22 * s, 5 * s))
            {
                g.FillPath(bg, path);
            }

            using var pen = new Pen(stopped ? Color.White : Color.FromArgb(0x7F, 0xE3, 0xD0), (stopped ? 1.8f : 2f) * s)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };
            var cx = (stopped ? 8 : 12) * s;
            var cy = 12 * s;
            var r = (stopped ? 4.5f : 6.5f) * s;
            for (var i = 0; i < 3; i++)
            {
                var a = Math.PI / 3 * i + Math.PI / 2;
                var dx = (float)(Math.Cos(a) * r);
                var dy = (float)(Math.Sin(a) * r);
                g.DrawLine(pen, cx - dx, cy - dy, cx + dx, cy + dy);
            }

            if (stopped)
            {
                using var bar = new SolidBrush(Color.White);
                g.FillRectangle(bar, 14 * s, 12 * s, 2 * s, 7 * s);
                g.FillRectangle(bar, 18 * s, 12 * s, 2 * s, 7 * s);
            }

            if (state is TrayState.Attention or TrayState.Error)
            {
                var color = state == TrayState.Attention ? Color.FromArgb(0xE3, 0xB1, 0x00) : Color.FromArgb(0xC4, 0x2B, 0x1C);
                using var dot = new SolidBrush(color);
                using var ring = new Pen(Color.White, 1.2f * s);
                g.FillEllipse(dot, 16 * s, 0, 8 * s, 8 * s);
                g.DrawEllipse(ring, 16 * s, 0, 8 * s, 8 * s);
            }
        }

        return Icon.FromHandle(bmp.GetHicon());
    }

    public static BitmapSource WindowIcon()
    {
        var icon = CreateIcon(TrayState.Running, 32);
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
        if (_current is not null)
        {
            DestroyIcon(_current.Handle);
            _current.Dispose();
        }
    }
}
