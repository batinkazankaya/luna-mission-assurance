using System.Drawing.Drawing2D;
using System.Globalization;

namespace Luna.App.Controls;

/// <summary>
/// Live aerospace GPS Ground-Track Radar plotting launch origin, horizontal drift trajectory,
/// anomaly waypoints, and current pulsing satellite position.
/// </summary>
internal sealed class GpsRadarControl : Control
{
    private IReadOnlyList<(double Lat, double Lon, bool HasAnomaly)> track = Array.Empty<(double, double, bool)>();
    private int currentIndex;

    public GpsRadarControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = ModernTheme.BgWindow;
        MinimumSize = new Size(160, 160);
    }

    public void SetTrack(IReadOnlyList<(double Lat, double Lon, bool HasAnomaly)> points, int activeIndex)
    {
        track = points;
        currentIndex = points.Count == 0 ? 0 : Math.Clamp(activeIndex, 0, points.Count - 1);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(ModernTheme.BgWindow);

        Rectangle card = new(0, 0, Width - 1, Height - 1);
        if (card.Width < 100 || card.Height < 100)
        {
            return;
        }

        using GraphicsPath cardPath = ModernTheme.CreateRoundedRect(card, 12);
        using SolidBrush cardBg = new(ModernTheme.BgCard);
        using Pen cardBorder = new(ModernTheme.BorderSubtle, 1f);
        g.FillPath(cardBg, cardPath);
        g.DrawPath(cardBorder, cardPath);

        using Font titleFont = new("Segoe UI Semibold", 9.5f);
        using Font smallFont = new("Segoe UI", 7.75f);
        using SolidBrush ink = new(ModernTheme.TextPrimary);
        using SolidBrush muted = new(ModernTheme.TextSecondary);

        g.DrawString("GPS Yörünge Radarı", titleFont, ink, 14, 10);

        int radarSize = Math.Min(Width - 36, Height - 68);
        if (radarSize < 60)
        {
            return;
        }

        float cx = Width / 2f;
        float cy = 36f + (radarSize / 2f);
        float radius = radarSize / 2f;

        // Radar background disc + concentric rings
        using SolidBrush disc = new(Color.FromArgb(12, 15, 23));
        g.FillEllipse(disc, cx - radius, cy - radius, radarSize, radarSize);

        using Pen ringPen = new(Color.FromArgb(45, 59, 130, 246), 1f);
        g.DrawEllipse(ringPen, cx - radius, cy - radius, radarSize, radarSize);
        g.DrawEllipse(ringPen, cx - (radius * 0.66f), cy - (radius * 0.66f), radarSize * 0.66f, radarSize * 0.66f);
        g.DrawEllipse(ringPen, cx - (radius * 0.33f), cy - (radius * 0.33f), radarSize * 0.33f, radarSize * 0.33f);
        g.DrawLine(ringPen, cx - radius, cy, cx + radius, cy);
        g.DrawLine(ringPen, cx, cy - radius, cx, cy + radius);

        g.DrawString("K", smallFont, muted, cx - 4, cy - radius + 2);
        g.DrawString("G", smallFont, muted, cx - 4, cy + radius - 14);
        g.DrawString("D", smallFont, muted, cx + radius - 12, cy - 6);
        g.DrawString("B", smallFont, muted, cx - radius + 3, cy - 6);

        if (track.Count == 0)
        {
            return;
        }

        // Convert lat/lon relative to launch origin in meters
        double originLat = track[0].Lat;
        double originLon = track[0].Lon;
        double cosLat = Math.Cos(originLat * Math.PI / 180.0);

        List<(double EastM, double NorthM, bool Anomaly)> local = track
            .Select(p => (
                (p.Lon - originLon) * 111320.0 * cosLat,
                (p.Lat - originLat) * 110540.0,
                p.HasAnomaly))
            .ToList();

        double maxRangeM = Math.Max(15.0, local.Max(p => Math.Sqrt((p.EastM * p.EastM) + (p.NorthM * p.NorthM))) * 1.25);

        PointF Map(double eastM, double northM) => new(
            cx + (float)(eastM / maxRangeM * (radius - 10)),
            cy - (float)(northM / maxRangeM * (radius - 10)));

        // Range label top-right
        string rangeLbl = string.Create(CultureInfo.InvariantCulture, $"R={maxRangeM:F0}m");
        SizeF rSz = g.MeasureString(rangeLbl, smallFont);
        g.DrawString(rangeLbl, smallFont, new SolidBrush(ModernTheme.AccentPrimaryHover), Width - rSz.Width - 14, 12);

        // Draw launch pad origin square
        PointF launchPt = Map(0, 0);
        using SolidBrush originBrush = new(ModernTheme.StatusOk);
        g.FillRectangle(originBrush, launchPt.X - 3.5f, launchPt.Y - 3.5f, 7f, 7f);

        // Draw trajectory trail up to current index
        if (currentIndex >= 1)
        {
            PointF[] trail = local.Take(currentIndex + 1).Select(p => Map(p.EastM, p.NorthM)).ToArray();
            using Pen trailPen = new(ModernTheme.AccentPrimary, 2.2f) { LineJoin = LineJoin.Round };
            g.DrawLines(trailPen, trail);
        }

        // Draw anomaly markers along track
        using SolidBrush anomBrush = new(ModernTheme.AccentCoral);
        for (int i = 0; i <= currentIndex && i < local.Count; i++)
        {
            if (local[i].Anomaly)
            {
                PointF ap = Map(local[i].EastM, local[i].NorthM);
                g.FillEllipse(anomBrush, ap.X - 3.5f, ap.Y - 3.5f, 7f, 7f);
            }
        }

        // Current pulsing satellite position
        (double curE, double curN, _) = local[currentIndex];
        PointF curPt = Map(curE, curN);
        using SolidBrush halo = new(Color.FromArgb(75, ModernTheme.AccentSky));
        g.FillEllipse(halo, curPt.X - 9, curPt.Y - 9, 18, 18);
        using SolidBrush dot = new(Color.White);
        using Pen ring = new(ModernTheme.AccentPrimary, 2f);
        g.FillEllipse(dot, curPt.X - 4, curPt.Y - 4, 8, 8);
        g.DrawEllipse(ring, curPt.X - 4, curPt.Y - 4, 8, 8);

        // Bottom coordinates & horizontal drift distance
        double driftM = Math.Sqrt((curE * curE) + (curN * curN));
        string footer = string.Create(
            CultureInfo.InvariantCulture,
            $"{track[currentIndex].Lat:F4}°, {track[currentIndex].Lon:F4}°  ·  {driftM:F1}m");
        SizeF fSz = g.MeasureString(footer, smallFont);
        g.DrawString(footer, smallFont, muted, (Width - fSz.Width) / 2f, Height - 24);
    }
}
