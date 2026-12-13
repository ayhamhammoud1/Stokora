using System.Drawing.Drawing2D;
using Stokora.Core;

namespace Stokora.Desktop;

internal sealed record PlotSeries(string Name, Color Color, IReadOnlyList<float?> Values, bool Dashed = false);

internal sealed class StockChart : Control
{
    private readonly ToolTip _tips = new();
    private RectangleF _plot;
    private int _hoverIndex = -1;
    private string[] _labels = [];
    private PlotSeries[] _series = [];
    private bool _bars;
    private int _separateAt = -1;

    public StockChart()
    {
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        AccessibleName = Words.Get("Stok verileri grafiği");
        ResizeRedraw = true;
        BackColor = Theme.Surface;
    }

    public void Set(string[] labels, PlotSeries[] series, bool bars = false, int separateAt = -1)
    {
        _labels = labels;
        _series = series;
        _bars = bars;
        _separateAt = separateAt;
        _hoverIndex = -1;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;
        _plot = RectangleF.FromLTRB(36 * s, 14 * s, Width - 14 * s, Height - 26 * s);
        if (_plot.Width < 10 || _plot.Height < 10 || _labels.Length == 0) return;
        var values = _series.SelectMany(group => group.Values).OfType<float>();
        var peak = values.DefaultIfEmpty(1).Max();
        var stepTarget = Math.Max(1, peak / 4);
        var magnitude = MathF.Pow(10, MathF.Floor(MathF.Log10(stepTarget)));
        var unit = (stepTarget / magnitude) switch { <= 1 => 1, <= 2 => 2, <= 2.5f => 2.5f, <= 5 => 5, _ => 10 };
        var step = Math.Max(1, unit * magnitude);
        var maximum = step * 4;
        var band = _plot.Width / _labels.Length;
        float X(int index) => _plot.Left + band * (index + .5f);
        float Y(float value) => _plot.Bottom - Math.Clamp(value / maximum, 0, 1) * _plot.Height;

        if (_separateAt > 0)
        {
            using var futureBrush = new SolidBrush(Theme.VioletTint);
            var x = _plot.Left + _separateAt * band;
            g.FillRectangle(futureBrush, x, _plot.Top, _plot.Right - x, _plot.Height);
        }
        using var grid = new Pen(Theme.Line);
        var interval = _plot.Height < 35 * s ? 4 : _plot.Height < 72 * s ? 2 : 1;
        for (var tick = 0; tick <= 4; tick += interval)
        {
            var y = Y(tick * step);
            g.DrawLine(grid, _plot.Left, y, _plot.Right, y);
            Theme.Text(g, (tick * step).ToString("0.#"), Theme.Font(8.5f),
                new Rectangle(0, (int)(y - 8 * s), (int)(30 * s), (int)(16 * s)), Theme.Muted, TextFormatFlags.Right);
        }

        var tickEvery = Math.Max(1, (int)Math.Ceiling(56 * s / band));
        for (var i = 0; i < _labels.Length; i += tickEvery)
            Theme.Text(g, _labels[i], Theme.Font(8.5f),
                new Rectangle((int)(X(i) - 26 * s), (int)(_plot.Bottom + 6 * s), (int)(52 * s), (int)(18 * s)),
                Theme.Muted, TextFormatFlags.HorizontalCenter);

        if (_bars)
        {
            var barWidth = Math.Min(17 * s, band * .24f);
            for (var seriesIndex = 0; seriesIndex < _series.Length; seriesIndex++)
            {
                var series = _series[seriesIndex];
                for (var i = 0; i < series.Values.Count; i++)
                {
                    if (series.Values[i] is not > 0) continue;
                    var top = Y(series.Values[i]!.Value);
                    var x = X(i) + (seriesIndex - _series.Length / 2f) * (barWidth + 3 * s);
                    Theme.Fill(g, new RectangleF(x, top, barWidth, _plot.Bottom - top), 3 * s, series.Color);
                }
            }
        }
        else
        {
            foreach (var series in _series)
            {
                using var pen = new Pen(series.Color, 2.5f * s)
                {
                    DashStyle = series.Dashed ? DashStyle.Dash : DashStyle.Solid,
                    StartCap = LineCap.Round, EndCap = LineCap.Round
                };
                using var dot = new SolidBrush(series.Color);
                PointF? previous = null;
                for (var i = 0; i < series.Values.Count; i++)
                {
                    if (series.Values[i] is not float value) { previous = null; continue; }
                    var point = new PointF(X(i), Y(value));
                    if (previous is PointF start) g.DrawLine(pen, start, point);
                    if (series.Dashed) g.FillEllipse(dot, point.X - 3 * s, point.Y - 3 * s, 6 * s, 6 * s);
                    previous = point;
                }
            }
        }
        if (_hoverIndex is >= 0 && _hoverIndex < _labels.Length)
        {
            using var guide = new Pen(Theme.Muted) { DashStyle = DashStyle.Dot };
            g.DrawLine(guide, X(_hoverIndex), _plot.Top, X(_hoverIndex), _plot.Bottom);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_plot.Contains(e.Location) || _labels.Length == 0) { ClearHover(); return; }
        int index = Math.Clamp((int)((e.X - _plot.Left) * _labels.Length / _plot.Width), 0, _labels.Length - 1);
        if (index == _hoverIndex) return;
        _hoverIndex = index;
        var entries = _series.Where(item => index < item.Values.Count && item.Values[index].HasValue)
            .Select(item => Words.Format("{0}  {1:0.#} adet", item.Name, item.Values[index]));
        _tips.Show(string.Join(Environment.NewLine, new[] { _labels[index] }.Concat(entries)), this,
            Math.Min(e.X + 12, Math.Max(0, Width - 145)), Math.Max(0, e.Y - 30), 3400);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { ClearHover(); base.OnMouseLeave(e); }
    protected override void Dispose(bool disposing) { if (disposing) _tips.Dispose(); base.Dispose(disposing); }

    private void ClearHover()
    {
        if (_hoverIndex < 0) return;
        _hoverIndex = -1;
        _tips.Hide(this);
        Invalidate();
    }
}
