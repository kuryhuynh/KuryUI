using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KuryUI.Core;
using KuryUI.Native;
using Forms = System.Windows.Forms;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace KuryUI.StageManager;

/// <summary>Data source for <see cref="StageStripWindow"/> (used by both Stage Manager and Left-Edge Quick Switcher).</summary>
public interface IWindowStripSource
{
    bool AutoShowWhenFree { get; }
    event Action StripChanged;
    IReadOnlyList<(RunningApp App, AppWindow Window)> GetStripWindows(Forms.Screen screen);
    ImageSource Snapshot(IntPtr hwnd);
    void TakeSnapshot(IntPtr hwnd);
    void Bring(RunningApp app, AppWindow window);
}

/// <summary>
/// Captures rounded-corner window snapshots via PrintWindow (PW_RENDERFULLCONTENT) with a bounded LRU cache.
/// Renders rounded corners and glass highlight directly in GDI+ to avoid retaining extra WPF RenderTargetBitmaps.
/// </summary>
internal static class WindowSnapshots
{
    private const int MaxEntries = 10;
    private const double MaxCardPixelWidth = 280.0;

    private static readonly object Sync = new();
    private static readonly LinkedList<(IntPtr Hwnd, BitmapSource Image)> Lru = new();
    private static readonly Dictionary<IntPtr, LinkedListNode<(IntPtr Hwnd, BitmapSource Image)>> Map = new();

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    public static ImageSource Get(IntPtr hwnd)
    {
        lock (Sync)
        {
            if (!Map.TryGetValue(hwnd, out var node)) return null;
            if (node != Lru.First)
            {
                Lru.Remove(node);
                Lru.AddFirst(node);
            }
            return node.Value.Image;
        }
    }

    public static void PruneDead()
    {
        lock (Sync)
        {
            foreach (var dead in Map.Keys.Where(h => !Win32.IsWindow(h)).ToList())
                RemoveLocked(dead);
        }
    }

    public static void Clear()
    {
        lock (Sync)
        {
            Map.Clear();
            Lru.Clear();
        }
    }

    public static void Set(IntPtr hwnd, BitmapSource image) { if (hwnd != IntPtr.Zero && image != null) Put(hwnd, image); }

    private static void Put(IntPtr hwnd, BitmapSource image)
    {
        lock (Sync)
        {
            RemoveLocked(hwnd);
            var node = Lru.AddFirst((hwnd, image));
            Map[hwnd] = node;
            while (Lru.Count > MaxEntries)
                RemoveLocked(Lru.Last!.Value.Hwnd);
        }
    }

    private static void RemoveLocked(IntPtr hwnd)
    {
        if (!Map.TryGetValue(hwnd, out var node)) return;
        Map.Remove(hwnd);
        Lru.Remove(node);
    }

    public static void Capture(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !Win32.IsWindow(hwnd) || Win32.IsIconic(hwnd)) return;
        try
        {
            var r = Win32.GetFrameBounds(hwnd);
            Win32.GetWindowRect(hwnd, out var full);
            if (full.Width <= 0 || full.Height <= 0) return;

            var crop = new Rectangle(r.Left - full.Left, r.Top - full.Top, r.Width, r.Height);
            crop.Intersect(new Rectangle(0, 0, full.Width, full.Height));
            if (crop.Width <= 0 || crop.Height <= 0) return;

            double k = Math.Min(1.0, MaxCardPixelWidth / crop.Width);
            int tw = Math.Max(4, (int)(crop.Width * k));
            int th = Math.Max(4, (int)(crop.Height * k));

            using var raw = new Bitmap(full.Width, full.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(raw))
            {
                IntPtr hdc = g.GetHdc();
                try { PrintWindow(hwnd, hdc, 2 /*PW_RENDERFULLCONTENT*/); }
                finally { g.ReleaseHdc(hdc); }
            }

            using var scaled = new Bitmap(tw, th, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(raw, new Rectangle(0, 0, tw, th), crop, GraphicsUnit.Pixel);
            }

            using var rounded = new Bitmap(tw, th, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(rounded))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                float radius = (float)Math.Clamp(Math.Min(tw, th) * 0.065, 6.0, 14.0);
                using var path = RoundedRect(0, 0, tw - 0.5f, th - 0.5f, radius);
                using var brush = new TextureBrush(scaled);
                g.FillPath(brush, path);

                using var edge = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0x5A, 0xFF, 0xFF, 0xFF), 1.4f);
                using var edgePath = RoundedRect(0.7f, 0.7f, Math.Max(1f, tw - 1.4f), Math.Max(1f, th - 1.4f), Math.Max(2f, radius - 0.5f));
                g.DrawPath(edge, edgePath);
            }

            var data = rounded.LockBits(new Rectangle(0, 0, tw, th), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                var bs = BitmapSource.Create(tw, th, 96, 96, PixelFormats.Pbgra32, null, data.Scan0, data.Stride * th, data.Stride);
                bs.Freeze();
                Put(hwnd, bs);
            }
            finally { rounded.UnlockBits(data); }
        }
        catch { /* missing snapshot falls back to frosted placeholder card */ }
    }

    private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
    {
        float d = Math.Min(Math.Min(w, h), r * 2);
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
