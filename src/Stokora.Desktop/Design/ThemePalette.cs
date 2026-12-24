using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using Stokora.Desktop.Adapters;
using static Stokora.Desktop.Design.ThemeTokens;

namespace Stokora.Desktop.Design;

internal static class ThemePalette
{
    internal static void Apply(Control root)
    {
        UpdateColors(root);
        root.Invalidate(true);
    }

    private static void UpdateColors(Control control)
    {
        // DevExpress paints its own internal children. Only change the application
        // overrides and let the selected WXI palette handle the rest.
        switch (control)
        {
            case StoreCommand command:
                command.RefreshPalette();
                return;
            case StoreGrid grid:
                grid.ApplyPalette();
                return;
            case ChartControl chart:
                ApplyChart(chart);
                return;
            case BaseEdit editor:
                var style = editor.Properties.Appearance;
                if (style.Options.UseBackColor) style.BackColor = Resolve(style.BackColor);
                if (style.Options.UseForeColor) style.ForeColor = Resolve(style.ForeColor);
                return;
        }

        var back = Resolve(control.BackColor);
        var fore = Resolve(control.ForeColor);
        if (back != control.BackColor) control.BackColor = back;
        if (fore != control.ForeColor) control.ForeColor = fore;
        if (control.HasChildren)
            foreach (Control child in control.Controls) UpdateColors(child);
    }

    private static void ApplyChart(ChartControl chart)
    {
        chart.BackColor = Surface;
        foreach (Series series in chart.Series)
        {
            series.View.Color = Resolve(series.View.Color);
            if (series.View is PieSeriesView)
                foreach (SeriesPoint point in series.Points) point.Color = Resolve(point.Color);
        }
        if (chart.Diagram is not XYDiagram plot) return;
        plot.DefaultPane.BackColor = Surface;
        plot.AxisY.GridLines.Color = Border;
        foreach (Axis2D axis in new Axis2D[] { plot.AxisX, plot.AxisY })
        {
            axis.Label.TextColor = TextMuted;
            axis.Color = Border;
        }
        foreach (ConstantLine line in plot.AxisX.ConstantLines) line.Color = Accent;
    }
}
