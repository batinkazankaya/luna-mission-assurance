using System.Drawing.Drawing2D;
using System.Globalization;

namespace Luna.App.Controls;

internal sealed record ChartSeriesData(
    string Label,
    Color StrokeColor,
    bool Dashed,
    IReadOnlyList<(double X, double Y)> Points,
    bool FillArea = false);

/// <summary>
/// Sleek rounded-card aerospace telemetry chart with gradient area fill, subtle hairlines,
/// anomaly pins, and live playback cursor.
/// </summary>
internal sealed class TelemetryChartControl : Control
{
    private string title = string.Empty;
    private string subtitle = string.Empty;
    private string yUnit = string.Empty;
    private IReadOnlyList<ChartSeriesData> seriesList = Array.Empty<ChartSeriesData>();
    private IReadOnlyList<double> anomalyXPositions = Array.Empty<double>();
    private (double X, double Y)? cursorPoint;

    public TelemetryChartControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = ModernTheme.BgWindow;
        MinimumSize = new Size(160, 120);
    }

    public void SetData(
        string chartTitle,
        string chartSubtitle,
        string unit,
        IReadOnlyList<ChartSeriesData> series,
        IReadOnlyList<double>? anomalies = null,
        (double X, double Y)? cursor = null)
    {
        title = chartTitle;
        subtitle = chartSubtitle;
        yUnit = unit;
        seriesList = series;
        anomalyXPositions = anomalies ?? Array.Empty<double>();
        cursorPoint = cursor;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(ModernTheme.BgWindow);

        Rectangle cardRect = new(0, 0, Width - 1, Height - 1);
        if (cardRect.Width <= 10 || cardRect.Height <= 10)
        {
            return;
        }

        using GraphicsPath cardPath = ModernTheme.CreateRoundedRect(cardRect, 12);
        using SolidBrush cardBg = new(ModernTheme.BgCard);
        using Pen cardBorder = new(ModernTheme.BorderSubtle, 1f);
        g.FillPath(cardBg, cardPath);
        g.DrawPath(cardBorder, cardPath);

        using Font titleFont = new("Segoe UI Semibold", 10.5f);
        using Font subFont = new("Segoe UI", 8.5f);
        using Font axisFont = new("Segoe UI", 8f);
        using SolidBrush inkBrush = new(ModernTheme.TextPrimary);
        using SolidBrush mutedBrush = new(ModernTheme.TextSecondary);

        g.DrawString(title, titleFont, inkBrush, 18, 13);
        if (!string.IsNullOrEmpty(subtitle))
        {
            g.DrawString(subtitle, subFont, mutedBrush, 18, 32);
        }

        // Top-right clean legend pills
        float legendX = Width - 18;
        for (int s = seriesList.Count - 1; s >= 0; s--)
        {
            ChartSeriesData item = seriesList[s];
            SizeF textSize = g.MeasureString(item.Label, axisFont);
            legendX -= textSize.Width + 24;
            if (legendX > 240)
            {
                using Pen samplePen = new(item.StrokeColor, 2.2f);
                if (item.Dashed)
                {
                    samplePen.DashStyle = DashStyle.Dash;
                }

                g.DrawLine(samplePen, legendX, 23, legendX + 14, 23);
                g.DrawString(item.Label, axisFont, mutedBrush, legendX + 18, 16);
            }
        }

        int padLeft = 60;
        int padRight = 22;
        int padTop = string.IsNullOrEmpty(subtitle) ? 46 : 56;
        int padBottom = 32;

        Rectangle plot = new(
            padLeft,
            padTop,
            Math.Max(20, Width - padLeft - padRight),
            Math.Max(20, Height - padTop - padBottom));

        List<(double X, double Y)> allPoints = seriesList.SelectMany(s => s.Points).ToList();
        if (allPoints.Count == 0)
        {
            using StringFormat center = new()
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString("Telemetri verisi bekleniyor...", subFont, mutedBrush, plot, center);
            return;
        }

        double minX = allPoints.Min(p => p.X);
        double maxX = Math.Max(minX + 1.0, allPoints.Max(p => p.X));
        double minY = allPoints.Min(p => p.Y);
        double maxY = allPoints.Max(p => p.Y);
        if (Math.Abs(maxY - minY) < 0.001)
        {
            minY = minY >= 0.0 ? 0.0 : minY - 1.0;
            maxY += 1.0;
        }
        else
        {
            double padY = (maxY - minY) * 0.12;
            minY = minY >= 0.0 ? 0.0 : (minY - padY);
            maxY += padY;
        }

        float MapX(double x) => plot.Left + (float)((x - minX) / (maxX - minX) * plot.Width);
        float MapY(double y) => plot.Bottom - (float)((y - minY) / (maxY - minY) * plot.Height);

        // Subtle horizontal hairlines
        using Pen gridPen = new(Color.FromArgb(26, 38, 56), 1f);
        for (int step = 0; step <= 4; step++)
        {
            double val = minY + ((maxY - minY) * step / 4.0);
            float py = MapY(val);
            g.DrawLine(gridPen, plot.Left, py, plot.Right, py);
            string label = string.Create(CultureInfo.InvariantCulture, $"{val:F0}{yUnit}");
            SizeF sz = g.MeasureString(label, axisFont);
            g.DrawString(label, axisFont, mutedBrush, plot.Left - sz.Width - 6, py - 7);
        }

        // X-axis ticks (start, mid, end)
        for (int t = 0; t <= 4; t++)
        {
            double tv = minX + ((maxX - minX) * t / 4.0);
            float px = MapX(tv);
            string tLabel = string.Create(CultureInfo.InvariantCulture, $"{tv:F0} s");
            SizeF sz = g.MeasureString(tLabel, axisFont);
            float drawX = Math.Clamp(px - (sz.Width / 2f), plot.Left, plot.Right - sz.Width);
            g.DrawString(tLabel, axisFont, mutedBrush, drawX, plot.Bottom + 7);
        }

        // Anomaly vertical hairlines
        using Pen anomalyPen = new(Color.FromArgb(130, ModernTheme.AccentCoral), 1.4f) { DashStyle = DashStyle.Dot };
        foreach (double ax in anomalyXPositions)
        {
            if (ax >= minX && ax <= maxX)
            {
                float px = MapX(ax);
                g.DrawLine(anomalyPen, px, plot.Top, px, plot.Bottom);
                using SolidBrush pin = new(ModernTheme.AccentCoral);
                g.FillEllipse(pin, px - 3, plot.Top - 3, 6, 6);
            }
        }

        // Series curves + optional smooth gradient area fill
        foreach (ChartSeriesData series in seriesList)
        {
            if (series.Points.Count < 2)
            {
                continue;
            }

            PointF[] pts = series.Points.Select(p => new PointF(MapX(p.X), MapY(p.Y))).ToArray();

            if (series.FillArea && pts.Length >= 2)
            {
                using GraphicsPath areaPath = new();
                areaPath.AddLines(pts);
                areaPath.AddLine(pts[^1].X, plot.Bottom, pts[0].X, plot.Bottom);
                areaPath.CloseFigure();

                using LinearGradientBrush grad = new(
                    new Rectangle(plot.Left, plot.Top, plot.Width, Math.Max(2, plot.Height)),
                    Color.FromArgb(62, series.StrokeColor),
                    Color.FromArgb(4, series.StrokeColor),
                    LinearGradientMode.Vertical);
                g.FillPath(grad, areaPath);
            }

            using Pen linePen = new(series.StrokeColor, series.Dashed ? 1.8f : 2.6f)
            {
                LineJoin = LineJoin.Round
            };
            if (series.Dashed)
            {
                linePen.DashStyle = DashStyle.Dash;
            }

            g.DrawLines(linePen, pts);
        }

        // Glowing playback cursor dot
        if (cursorPoint.HasValue)
        {
            float cx = MapX(cursorPoint.Value.X);
            float cy = MapY(cursorPoint.Value.Y);
            using SolidBrush halo = new(Color.FromArgb(75, ModernTheme.AccentPrimary));
            g.FillEllipse(halo, cx - 10, cy - 10, 20, 20);
            using SolidBrush dotBrush = new(Color.White);
            using Pen ringPen = new(ModernTheme.AccentPrimary, 2.5f);
            g.FillEllipse(dotBrush, cx - 5, cy - 5, 10, 10);
            g.DrawEllipse(ringPen, cx - 5, cy - 5, 10, 10);
        }
    }
}
