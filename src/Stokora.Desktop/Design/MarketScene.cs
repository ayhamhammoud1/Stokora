using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace Stokora.Desktop.Design;

// The monitor and its live WinForms content share the same viewport at every size.
internal sealed class MarketScene : Panel
{
    private readonly Control _screen;
    private readonly Bitmap _day = LoadPhoto("day"), _night = LoadPhoto("night");
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();
    private TaskCompletionSource? _opening;
    private Bitmap? _preview;
    private Bitmap? _dashboard;
    private static bool _introPlayed;
    private bool _intro;
    private const int IntroMs = 1980, OpenMs = 520;
    private int Rim => Math.Max(8, (int)(Height * .024));
    private Rectangle DisplayArea => new((int)(Width * .185) + Rim, (int)(Height * .07) + Rim,
        (int)(Width * .63) - 2 * Rim, (int)(Height * .802) - 2 * Rim);

    internal MarketScene(Control screen)
    {
        DoubleBuffered = ResizeRedraw = true;
        Dock = DockStyle.Fill;
        BackColor = LoginPalette.Canvas;
        _screen = screen;
        Controls.Add(screen);
        _timer.Tick += (_, _) =>
        {
            if (_clock.ElapsedMilliseconds >= (_intro ? IntroMs : OpenMs)) Finish();
            Invalidate();
        };
        MouseDown += (_, _) => SkipIntro();
    }

    private static Bitmap LoadPhoto(string key)
    {
        using var stream = typeof(MarketScene).Assembly.GetManifestResourceStream($"Stokora.market-{key}.jpg")!;
        using var photo = Image.FromStream(stream);
        return new Bitmap(photo);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_screen != null && DisplayArea.Width > 0 && DisplayArea.Height > 0)
            _screen.Bounds = DisplayArea;
    }

    internal void Start()
    {
        if (_introPlayed || !ThemeTokens.AnimationsEnabled) return;
        _introPlayed = true;
        _intro = true;
        _screen.Visible = false;
    }

    internal void Play()
    {
        if (!_intro) return;
        if ((long)_screen.Width * _screen.Height > 12000000) { Finish(); return; }
        try
        {
            _preview = new Bitmap(_screen.Width, _screen.Height);
            _screen.Visible = true;
            _screen.DrawToBitmap(_preview, _screen.ClientRectangle);
            _screen.Visible = false;
            _clock.Restart();
            _timer.Start();
        }
        catch (Exception ex) { Diagnostics.Write("intro", ex); Finish(); }
    }

    internal bool SkipIntro()
    {
        if (!_intro) return false;
        Finish();
        return true;
    }

    internal Task OpenAsync(Bitmap dashboard)
    {
        _opening = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _dashboard = dashboard;
        _screen.Visible = false;
        _clock.Restart();
        _timer.Start();
        return _opening.Task;
    }

    private void Finish()
    {
        _timer.Stop();
        _clock.Stop();
        _preview?.Dispose();
        _preview = null;
        if (_intro)
        {
            _intro = false;
            _screen.Visible = true;
            _screen.SelectNextControl(null, true, true, true, false);
        }
        else
        {
            _dashboard = null;
            _opening?.TrySetResult();
            _opening = null;
        }
        Invalidate();
    }

    private static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 80 || Height < 80) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.Bilinear;
        var time = (float)_clock.Elapsed.TotalMilliseconds;
        var intro = _intro ? 1 - Ease((time - 650) / (IntroMs - 650)) : 0;
        var zoom = _dashboard == null ? 0 : Ease(time / OpenMs);
        var canvas = LoginPalette.Canvas;
        if (!_intro || time >= 630)
        {
            var state = g.Save();
            var area = DisplayArea;
            var cx = Width * .5f;
            var cy = area.Y + area.Height * .5f;
            var scale = 1 - .43f * intro + zoom * (Math.Max((float)Width / area.Width, (float)Height / area.Height) - 1);
            // The shelves track the camera more slowly than the foreground.
            var d = .055f * (1 - intro) + .24f * zoom;
            g.DrawImage(LoginPalette.Dark ? _night : _day,
                new RectangleF(-Width * d / 2, -Height * d / 2, Width * (1 + d), Height * (1 + d)));
            if (LoginPalette.Dark)
            {
                using var shadow = new SolidBrush(Color.FromArgb(32, 9, 5, 25));
                g.FillRectangle(shadow, ClientRectangle);
            }
            g.TranslateTransform(cx + intro * Width * .035f, cy + intro * Height * .088f + zoom * (Height / 2f - cy));
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-cx, -cy);
            DrawTerminal(g, area, Rim);
            if (_dashboard != null) g.DrawImage(_dashboard, area);
            else if (_preview != null)
            {
                using var mask = Theme.Rounded(area, Rim * .8f);
                g.SetClip(mask, CombineMode.Intersect);
                g.DrawImage(_preview, area);
                using var dim = new SolidBrush(Color.FromArgb((int)(225 * intro), Color.Black));
                g.FillRectangle(dim, area);
            }
            g.Restore(state);
        }
        if (_intro && time < 1000)
        {
            var alpha = 1 - Ease((time - 630) / 370);
            using var cover = new SolidBrush(Color.FromArgb((int)(alpha * 255), canvas));
            g.FillRectangle(cover, ClientRectangle);
            var size = Math.Min(Width, Height) * (.145f - .03f * Ease(time / 760));
            AtelierMark.DrawSymbol(g, (Width-size)/2, (Height-size)/2, size,
                Color.FromArgb((int)(255 * alpha), LoginPalette.Accent), Ease(time / 570));
        }
    }

    private static void DrawTerminal(Graphics g, Rectangle area, int rim)
    {
        var outer = Rectangle.Inflate(area, rim, rim);
        float x = outer.Left + outer.Width * .5f, w = outer.Width, y = outer.Bottom - rim * .5f;
        using var metal = new LinearGradientBrush(new PointF(x,y),new PointF(x,y+rim*5.4f),Color.Black,Color.FromArgb(85,78,82));
        g.FillPolygon(metal, new PointF[] { new(x-w*.13f,y), new(x+w*.13f,y), new(x+w*.17f,y+rim*5.1f), new(x-w*.17f,y+rim*5.1f) });
        g.FillPolygon(metal, new PointF[] { new(x-w*.19f,y+rim*5), new(x+w*.19f,y+rim*5), new(x+w*.26f,y+rim*6.1f), new(x-w*.26f,y+rim*6.1f) });
        Theme.Fill(g, new RectangleF(outer.X,outer.Y+rim*.29f,w,outer.Height), rim*1.5f,Color.FromArgb(210,5,4,8));
        using var frame = Theme.Rounded(outer, rim * 1.55f);
        using var gradient = new LinearGradientBrush(outer,Color.FromArgb(60,59,65),Color.FromArgb(13,12,16),50f);
        gradient.InterpolationColors = new ColorBlend
        {
            Colors = [Color.FromArgb(66,65,71), Color.FromArgb(20,19,23), Color.FromArgb(11,10,14), Color.FromArgb(43,41,46)],
            Positions = [0, .28f, .68f, 1]
        };
        g.FillPath(gradient,frame);
        using var edge = new Pen(Color.FromArgb(135,Color.Silver),1.3f);
        g.DrawPath(edge,frame);
        Theme.Fill(g, Rectangle.Inflate(area,1,1),rim*.85f,Color.Black);
        g.FillEllipse(Brushes.Black,x-3,outer.Top+rim*.5f-3,6,6);
        g.FillEllipse(Brushes.SlateGray,x-1,outer.Top+rim*.5f-2,2,2);
        g.FillEllipse(Brushes.Aquamarine,area.Right-rim*2.6f,area.Bottom+rim*.47f,3,3);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _opening?.TrySetResult();
            _preview?.Dispose();
            _day.Dispose();
            _night.Dispose();
        }
        base.Dispose(disposing);
    }
}
