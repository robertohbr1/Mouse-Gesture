using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MouseKeyb;

/// <summary>
/// Dynamically renders crisp tray and window icons for active and paused states.
/// </summary>
public static class TrayIconGenerator
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>
    /// Creates a 32x32 System.Drawing.Icon representing MouseKeyb active or paused state.
    /// </summary>
    public static Icon CreateTrayIcon(bool isPaused)
    {
        using var bitmap = CreateIconBitmap(32, isPaused);
        IntPtr hIcon = bitmap.GetHicon();
        try
        {
            using var tempIcon = Icon.FromHandle(hIcon);
            return (Icon)tempIcon.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    /// <summary>
    /// Creates an ImageSource suitable for WPF Window.Icon.
    /// </summary>
    public static ImageSource CreateWindowIconSource()
    {
        using var bitmap = CreateIconBitmap(64, isPaused: false);
        IntPtr hBitmap = bitmap.GetHbitmap();
        try
        {
            var src = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        finally
        {
            DeleteObject(hBitmap);
        }
    }

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    private static Bitmap CreateIconBitmap(int size, bool isPaused)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(System.Drawing.Color.Transparent);

        var bgColor = System.Drawing.Color.FromArgb(255, 18, 20, 28);
        var accentColor = isPaused
            ? System.Drawing.Color.FromArgb(255, 255, 183, 77)
            : System.Drawing.Color.FromArgb(255, 0, 210, 255);

        float margin = size * 0.08f;
        float diameter = size - margin * 2;
        using (var bgBrush = new SolidBrush(bgColor))
        {
            g.FillEllipse(bgBrush, margin, margin, diameter, diameter);
        }

        using (var borderPen = new System.Drawing.Pen(accentColor, Math.Max(1.5f, size * 0.08f)))
        {
            g.DrawEllipse(borderPen, margin, margin, diameter, diameter);
        }

        if (isPaused)
        {
            DrawPauseBars(g, size, accentColor);
        }
        else
        {
            DrawGestureStroke(g, size, accentColor);
        }

        return bmp;
    }

    private static void DrawGestureStroke(Graphics g, int size, System.Drawing.Color accentColor)
    {
        using var strokePen = new System.Drawing.Pen(accentColor, Math.Max(2f, size * 0.11f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        var p1 = new PointF(size * 0.30f, size * 0.32f);
        var p2 = new PointF(size * 0.56f, size * 0.32f);
        var p3 = new PointF(size * 0.34f, size * 0.68f);
        var p4 = new PointF(size * 0.70f, size * 0.68f);
        g.DrawLines(strokePen, new[] { p1, p2, p3, p4 });
    }

    private static void DrawPauseBars(Graphics g, int size, System.Drawing.Color accentColor)
    {
        using var brush = new SolidBrush(accentColor);
        float barW = size * 0.12f;
        float barH = size * 0.40f;
        float top = size * 0.30f;
        g.FillRectangle(brush, size * 0.33f, top, barW, barH);
        g.FillRectangle(brush, size * 0.55f, top, barW, barH);
    }
}
