using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StintikPlayer;

/// <summary>Иконка в системном трее и её контекстное меню.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _notify;
    private readonly ToolStripMenuItem _topmostItem;

    public event Action? ToggleVisibility;
    public event Action? ToggleTopmost;
    public event Action? ExitRequested;

    public TrayIcon(bool topmost)
    {
        var menu = new ContextMenuStrip();

        var showItem = new ToolStripMenuItem("Показать / скрыть");
        showItem.Click += (_, _) => ToggleVisibility?.Invoke();

        _topmostItem = new ToolStripMenuItem("Поверх всех окон") { Checked = topmost };
        _topmostItem.Click += (_, _) => ToggleTopmost?.Invoke();

        var exitItem = new ToolStripMenuItem("Выход");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(showItem);
        menu.Items.Add(_topmostItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notify = new NotifyIcon
        {
            Icon = CreateIcon(),
            Text = "Stintik Player",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _notify.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                ToggleVisibility?.Invoke();
        };
    }

    public void SetTopmostChecked(bool value) => _topmostItem.Checked = value;

    public void ShowBalloon(string title, string text)
    {
        try
        {
            _notify.ShowBalloonTip(3500, title, text, ToolTipIcon.None);
        }
        catch
        {
            // balloon tips are optional
        }
    }

    public void Dispose()
    {
        _notify.Visible = false;
        _notify.Dispose();
    }

    private static Icon CreateIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var path = RoundedRect(new RectangleF(1, 1, 30, 30), 9f);
            using var brush = new LinearGradientBrush(
                new PointF(0, 0), new PointF(32, 32),
                Color.FromArgb(167, 139, 250), Color.FromArgb(236, 72, 153));
            g.FillPath(brush, path);

            using var white = new SolidBrush(Color.White);
            g.FillRectangle(white, 8.5f, 15f, 3.4f, 9f);
            g.FillRectangle(white, 14.3f, 10f, 3.4f, 14f);
            g.FillRectangle(white, 20.1f, 13f, 3.4f, 11f);
        }

        IntPtr handle = bmp.GetHicon();
        try
        {
            using var tmp = Icon.FromHandle(handle);
            return (Icon)tmp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2f;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
