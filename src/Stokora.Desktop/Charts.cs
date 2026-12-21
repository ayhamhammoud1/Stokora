using DevExpress.Utils;
using DevExpress.XtraCharts;
using Stokora.Core;

namespace Stokora.Desktop;

internal sealed record PlotSeries(string Name, Color Color, IReadOnlyList<float?> Values, bool Dashed = false);

internal sealed class StockChart : ChartControl
{
    public StockChart()
    {
        Dock = DockStyle.Fill;
        AccessibleName = Words.Get("Stok verileri grafiği");
        BorderOptions.Visibility = DefaultBoolean.False;
        Legend.Visibility = DefaultBoolean.False;
        BackColor = Theme.Surface;
        CrosshairEnabled = DefaultBoolean.True;
        CrosshairOptions.ShowArgumentLabels = true;
        CrosshairOptions.ShowValueLabels = false;
        CrosshairOptions.ShowOnlyInFocusedPane = true;
    }

    public void Set(string[] labels, PlotSeries[] series, bool bars = false, int separateAt = -1)
    {
        Series.Clear();
        foreach (var data in series)
        {
            var line = new Series(data.Name, bars && Series.Count == 0 ? ViewType.Bar : ViewType.Line)
            {
                ArgumentScaleType = ScaleType.Qualitative,
                LabelsVisibility = DefaultBoolean.False,
                CrosshairLabelPattern = "{S}  {V:#,##0.##}"
            };
            line.View.Color = data.Color;
            if (line.View is LineSeriesView view)
            {
                view.LineStyle.Thickness = 3;
                view.LineStyle.DashStyle = data.Dashed ? DevExpress.XtraCharts.DashStyle.Dash : DevExpress.XtraCharts.DashStyle.Solid;
                view.MarkerVisibility = DefaultBoolean.True;
                view.LineMarkerOptions.Size = bars ? 8 : 5;
            }
            if (line.View is SideBySideBarSeriesView bar)
            {
                bar.Border.Visibility = DefaultBoolean.False;
                bar.BarWidth = 0.48;
                bar.FillStyle.FillMode = FillMode.Solid;
            }
            for (int i = 0; i < labels.Length; i++)
                line.Points.Add(data.Values[i] is float v ? new SeriesPoint(labels[i], (double)v) : new SeriesPoint(labels[i]));
            Series.Add(line);
        }

        if (Diagram is not XYDiagram plot) return;
        plot.DefaultPane.BackColor = Theme.Surface;
        plot.DefaultPane.BorderVisible = false;
        plot.DefaultPane.FillStyle.FillMode = FillMode.Solid;
        plot.AxisX.GridLines.Visible = false;
        plot.AxisY.GridLines.Visible = true;
        plot.AxisY.GridLines.Color = Theme.Line;
        foreach (Axis2D axis in new Axis2D[] { plot.AxisX, plot.AxisY })
        {
            axis.Label.TextColor = Theme.Muted;
            axis.Label.Font = Theme.Font(9);
            axis.Tickmarks.Visible = false;
            axis.Tickmarks.MinorVisible = false;
            axis.Color = Theme.Line;
        }
        plot.AxisX.ConstantLines.Clear();
        if (separateAt > 0 && separateAt < labels.Length)
            plot.AxisX.ConstantLines.Add(new ConstantLine("", labels[separateAt]) { Color = Theme.Primary });
    }
}
