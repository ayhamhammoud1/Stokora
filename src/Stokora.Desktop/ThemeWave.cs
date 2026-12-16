using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Stokora.Desktop;

// Only the application's client area is painted, never the desktop or other windows.
internal sealed class ThemeWave(Form owner, Point center, Bitmap before) : IDisposable
{
    private Bitmap? _before = before;

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool GetSetting(uint action, uint param, out int value, uint flags);

    public static ThemeWave? Capture(Control trigger)
    {
        const uint ClientAreaAnimation = 0x1042;
        if (trigger.FindForm() is not { Visible: true } form || SystemInformation.HighContrast ||
            GetSetting(ClientAreaAnimation, 0, out var enabled, 0) && enabled == 0) return null;

        foreach (var active in form.Controls.OfType<Overlay>().ToArray()) active.Dispose();
        if (form.Controls.Count != 1) return null;
        var bounds = form.Controls[0].RectangleToScreen(form.Controls[0].ClientRectangle);
        var button = trigger.RectangleToScreen(trigger.ClientRectangle);
        var origin = new Point(button.Left + button.Width / 2 - bounds.Left, button.Top + button.Height / 2 - bounds.Top);
        return Snapshot(form) is { } image ? new ThemeWave(form, origin, image) : null;
    }

    private static Bitmap? Snapshot(Form form)
    {
        var size = form.Controls[0].Size;
        if (size.Width < 1 || size.Height < 1 || (long)size.Width * size.Height > 12_000_000) return null;
        Bitmap? image = null;
        try
        {
            image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppRgb);
            form.Controls[0].DrawToBitmap(image, new Rectangle(Point.Empty, size));
            return image;
        }
        catch (Exception error) when (error is ArgumentException or ExternalException or OutOfMemoryException)
        {
            image?.Dispose();
            Diagnostics.Write("theme-preview", error);
            return null;
        }
    }

    public void Reveal(bool night)
    {
        if (_before is null || owner.IsDisposed || owner.Controls.Count != 1 || _before.Size != owner.Controls[0].Size ||
            Snapshot(owner) is not { } after) return;
        var layer = new Overlay(_before, after, center, night, owner.Controls[0]);
        _before = null; // The overlay now owns both images.
        owner.Controls.Add(layer);
        layer.BringToFront();
        layer.Play();
    }

    public void Dispose() => _before?.Dispose();

    private sealed class Overlay : Control
    {
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
        private readonly Stopwatch _clock = new();
        private readonly Bitmap _day, _night;
        private readonly TextureBrush _nightBrush;
        private readonly Point _origin;
        private readonly bool _expanding;
        private readonly float _reach, _band;

        public Overlay(Bitmap before, Bitmap after, Point origin, bool night, Control content)
        {
            _day = night ? before : after;
            _night = night ? after : before;
            _nightBrush = new TextureBrush(_night, WrapMode.Clamp);
            _origin = origin;
            _expanding = night;
            Bounds = content.Bounds;
            Name = "ThemeWave";
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.Opaque | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            var dx = Math.Max(origin.X, Width - origin.X);
            var dy = Math.Max(origin.Y, Height - origin.Y);
            _reach = MathF.Sqrt(dx * dx + dy * dy) + 2;
            _band = Math.Min(64 * before.Width / 1000f, _reach * .065f);
            _timer.Tick += (_, _) =>
            {
                if (_clock.ElapsedMilliseconds >= 380 || content.IsDisposed || content.Bounds != Bounds || !Visible) Dispose();
                else Invalidate();
            };
        }

        public void Play()
        {
            _clock.Start();
            _timer.Start();
            Refresh();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var t = Math.Clamp((float)_clock.Elapsed.TotalMilliseconds / 380, 0, 1);
            var eased = 1 - MathF.Pow(1 - t, 3);
            var r = (_expanding ? eased : 1 - eased) * (_reach + 3 * _band) - 3 * _band;
            g.DrawImageUnscaled(_day, 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Successively darker translucent bands lead the solid night image.
            FillBand(3, 44);
            FillBand(2, 68);
            FillBand(1, 103);
            if (r <= 0) return;
            g.FillEllipse(_nightBrush, _origin.X - r, _origin.Y - r, 2 * r, 2 * r);

            void FillBand(int index, int alpha)
            {
                float radius = r + index * _band;
                if (radius <= 0) return;
                using var tint = new SolidBrush(Color.FromArgb(alpha, 17, 27, 41));
                g.FillEllipse(tint, _origin.X - radius, _origin.Y - radius, 2 * radius, 2 * radius);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                _timer.Dispose();
                _nightBrush.Dispose();
                _day.Dispose();
                _night.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
