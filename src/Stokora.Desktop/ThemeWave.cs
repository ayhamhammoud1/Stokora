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

    internal static Bitmap? Snapshot(Form form)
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
        if (_before is null || owner.IsDisposed || owner.Controls.Count != 1 ||
            _before.Size != owner.Controls[0].Size) return;
        var layer = new Overlay(_before, center, night, owner.Controls[0]);
        _before = null;
        // The overlay is manually sized. Adding it must not reflow the entire page.
        owner.SuspendLayout();
        try
        {
            owner.Controls.Add(layer);
            layer.BringToFront();
        }
        finally { owner.ResumeLayout(false); }
        layer.Play();
    }

    public void Dispose() => _before?.Dispose();

    // The old page stays on this layer. Shrinking its visible region uncovers the
    // live page, including any charts or rows that finish loading during the wave.
    private sealed class Overlay : Control
    {
        private const int DurationMs = 380;
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
        private readonly Stopwatch _clock = new();
        private double _progressMs;
        private readonly Bitmap _before;
        private readonly Control _content;
        private readonly Point _origin;
        private readonly bool _expanding;
        private readonly float _reach;

        public Overlay(Bitmap before, Point origin, bool night, Control content)
        {
            _before = before;
            _content = content;
            _origin = origin;
            _expanding = night;
            Bounds = content.Bounds;
            Name = "ThemeWave";
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint, true);
            var dx = Math.Max(origin.X, Width - origin.X);
            var dy = Math.Max(origin.Y, Height - origin.Y);
            _reach = MathF.Sqrt(dx * dx + dy * dy) + 2;
            _timer.Tick += Advance;
        }

        public void Play()
        {
            // Start counting on the first UI tick, after pending layout and data binding.
            // Starting before the window has painted can skip half the wave on slower PCs.
            _timer.Start();
        }

        private void Advance(object? sender, EventArgs e)
        {
            if (_content.IsDisposed ||
                _content.Bounds != Bounds || !Visible)
            {
                Dispose();
                return;
            }

            // Limit jumps when a chart or grid is still binding on the UI thread.
            _progressMs += _clock.IsRunning ? Math.Min(32, _clock.Elapsed.TotalMilliseconds) : 12;
            _clock.Restart();
            if (_progressMs >= DurationMs)
            {
                Dispose();
                return;
            }
            float t = (float)_progressMs / DurationMs;
            float eased = t * (2 - t);
            float radius = Math.Max(1, _reach * (_expanding ? eased : 1 - eased));
            using var circle = new GraphicsPath();
            circle.AddEllipse(_origin.X - radius, _origin.Y - radius, 2 * radius, 2 * radius);
            var visible = new Region(ClientRectangle);
            if (_expanding) visible.Exclude(circle);
            else visible.Intersect(circle);
            var previous = Region;
            Region = visible;
            previous?.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e) =>
            e.Graphics.DrawImageUnscaled(_before, 0, 0);

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                _timer.Dispose();
                _before.Dispose();
                var previous = Region;
                Region = null;
                previous?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
