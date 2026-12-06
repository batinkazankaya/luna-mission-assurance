using System.Drawing.Drawing2D;
using System.Globalization;

namespace Luna.App.Controls;

/// <summary>
/// Modern aerospace Primary Flight Display (PFD) / Artificial Horizon driven by live BNO055 Pitch, Roll, and Yaw.
/// Uses aviation-standard solid (+pitch) / dashed (-pitch) ladder, moving roll bank pointer, and perspective ground lines.
/// </summary>
internal sealed class ArtificialHorizonControl : Control
{
    private double pitchDeg;
    private double rollDeg;
    private double yawDeg;

    public ArtificialHorizonControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = ModernTheme.BgWindow;
        MinimumSize = new Size(160, 160);
    }

    public void UpdateAttitude(double pitch, double roll, double yaw)
    {
        pitchDeg = Math.Clamp(pitch, -60.0, 60.0);
        rollDeg = Math.Clamp(roll, -90.0, 90.0);
        yawDeg = ((yaw % 360.0) + 360.0) % 360.0;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(ModernTheme.BgWindow);

        Rectangle card = new(0, 0, Width - 1, Height - 1);
        if (card.Width < 110 || card.Height < 110)
        {
            return;
        }

        using GraphicsPath cardPath = ModernTheme.CreateRoundedRect(card, 12);
        using SolidBrush cardBg = new(ModernTheme.BgCard);
        using Pen cardBorder = new(ModernTheme.BorderSubtle, 1f);
        g.FillPath(cardBg, cardPath);
        g.DrawPath(cardBorder, cardPath);

        using Font titleFont = new("Segoe UI Semibold", 9.5f);
        using Font smallFont = new("Segoe UI Semibold", 7.75f);
        using SolidBrush ink = new(ModernTheme.TextPrimary);
        using SolidBrush muted = new(ModernTheme.TextSecondary);
        using SolidBrush blueBrush = new(ModernTheme.AccentPrimaryHover);

        g.DrawString("Yapay Ufuk (PFD)", titleFont, ink, 14, 10);
        string hdgText = string.Create(CultureInfo.InvariantCulture, $"YÖN {yawDeg:000}°");
        SizeF hdgSz = g.MeasureString(hdgText, smallFont);
        g.DrawString(hdgText, smallFont, blueBrush, Width - hdgSz.Width - 14, 12);

        int dialSize = Math.Min(Width - 36, Height - 70);
        if (dialSize < 70)
        {
            return;
        }

        float cx = Width / 2f;
        float cy = 36f + (dialSize / 2f);
        float radius = dialSize / 2f;
        RectangleF dialRect = new(cx - radius, cy - radius, dialSize, dialSize);

        // 1. Clipped aerospace sky / ground attitude sphere
        GraphicsState saved = g.Save();
        using (GraphicsPath clipCircle = new())
        {
            clipCircle.AddEllipse(dialRect);
            g.SetClip(clipCircle);

            g.TranslateTransform(cx, cy);
            g.RotateTransform((float)(-rollDeg));

            // Balanced scale (+/- 50 deg across radius) so BOTH sky & ground stay clearly visible
            float pxPerDeg = radius / 52f;
            float pitchOffset = (float)(pitchDeg * pxPerDeg);
            float span = radius * 2.8f;

            // Upper sky hemisphere (crisp aerospace cobalt -> sky blue)
            using (LinearGradientBrush sky = new(
                new RectangleF(-span, -span + pitchOffset, span * 2, span),
                Color.FromArgb(14, 38, 88),
                Color.FromArgb(37, 118, 224),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(sky, -span, -span + pitchOffset, span * 2, span);
            }

            // Lower ground hemisphere (clean obsidian-slate, never muddy brown)
            using (LinearGradientBrush ground = new(
                new RectangleF(-span, pitchOffset, span * 2, span),
                Color.FromArgb(30, 38, 52),
                Color.FromArgb(11, 14, 21),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(ground, -span, pitchOffset, span * 2, span);
            }

            // Subtle ground perspective radial grid lines for unmistakable depth
            using Pen groundGrid = new(Color.FromArgb(38, 148, 163, 184), 1f);
            for (int r = -3; r <= 3; r++)
            {
                g.DrawLine(groundGrid, r * 14f, pitchOffset, r * 78f, pitchOffset + (radius * 1.4f));
            }

            // Bright crisp horizon line with soft sky glow
            using Pen glowHorizon = new(Color.FromArgb(90, 147, 197, 253), 4f);
            using Pen horizonPen = new(Color.FromArgb(245, 248, 250, 252), 2f);
            g.DrawLine(glowHorizon, -span, pitchOffset, span, pitchOffset);
            g.DrawLine(horizonPen, -span, pitchOffset, span, pitchOffset);

            // Aviation pitch ladder every 5 deg (solid = nose up, dashed = nose down)
            using Pen upPen = new(Color.FromArgb(225, 241, 245, 249), 1.4f);
            using Pen downPen = new(Color.FromArgb(205, 191, 219, 254), 1.3f) { DashStyle = DashStyle.Dash };
            using SolidBrush ladderText = new(Color.FromArgb(230, 241, 245, 249));
            using Font ladderFont = new("Segoe UI Semibold", 6.8f);

            for (int deg = -40; deg <= 40; deg += 5)
            {
                if (deg == 0)
                {
                    continue;
                }

                float y = pitchOffset - (deg * pxPerDeg);
                bool major = deg % 10 == 0;
                float halfW = major ? radius * 0.30f : radius * 0.14f;
                Pen pen = deg > 0 ? upPen : downPen;

                // Split bar with center gap so center reticle stays clean
                g.DrawLine(pen, -halfW, y, -8f, y);
                g.DrawLine(pen, 8f, y, halfW, y);

                if (major)
                {
                    // Short end ticks pointing toward horizon
                    float tickDir = deg > 0 ? 4f : -4f;
                    g.DrawLine(pen, -halfW, y, -halfW, y + tickDir);
                    g.DrawLine(pen, halfW, y, halfW, y + tickDir);

                    string lbl = Math.Abs(deg).ToString(CultureInfo.InvariantCulture);
                    g.DrawString(lbl, ladderFont, ladderText, halfW + 3f, y - 6f);
                    SizeF lsz = g.MeasureString(lbl, ladderFont);
                    g.DrawString(lbl, ladderFont, ladderText, -halfW - lsz.Width - 2f, y - 6f);
                }
            }
        }

        g.Restore(saved);

        // 2. Top Roll Bank Scale Arc (-60..+60 deg) + Moving Sky Pointer Triangle
        using Pen arcPen = new(Color.FromArgb(140, 203, 213, 225), 1.3f);
        g.DrawArc(arcPen, cx - radius + 5, cy - radius + 5, (radius - 5) * 2, (radius - 5) * 2, -150, 120);

        foreach (int angle in new[] { -60, -45, -30, -15, 0, 15, 30, 45, 60 })
        {
            double rad = (angle - 90) * Math.PI / 180.0;
            float rOut = radius - 5f;
            float rIn = rOut - (angle % 30 == 0 ? 8f : 5f);
            using Pen tickPen = new(angle == 0 ? ModernTheme.AccentAmber : ModernTheme.TextSecondary, angle == 0 ? 2f : 1.2f);
            g.DrawLine(
                tickPen,
                cx + (float)(Math.Cos(rad) * rIn),
                cy + (float)(Math.Sin(rad) * rIn),
                cx + (float)(Math.Cos(rad) * rOut),
                cy + (float)(Math.Sin(rad) * rOut));
        }

        // Live rotating roll pointer triangle along top arc
        double rollRad = (-rollDeg - 90.0) * Math.PI / 180.0;
        float tipR = radius - 14f;
        float baseR = radius - 22f;
        double delta = 0.085;
        PointF[] rollTri =
        {
            new(cx + (float)(Math.Cos(rollRad) * tipR), cy + (float)(Math.Sin(rollRad) * tipR)),
            new(cx + (float)(Math.Cos(rollRad - delta) * baseR), cy + (float)(Math.Sin(rollRad - delta) * baseR)),
            new(cx + (float)(Math.Cos(rollRad + delta) * baseR), cy + (float)(Math.Sin(rollRad + delta) * baseR))
        };
        using (SolidBrush triBrush = new(ModernTheme.AccentSky))
        {
            g.FillPolygon(triBrush, rollTri);
        }

        // 3. Fixed Center Aerospace Bore-Sight Reticle (wings + center dot)
        using Pen reticleGlow = new(Color.FromArgb(90, ModernTheme.AccentAmber), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using Pen reticlePen = new(ModernTheme.AccentAmber, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(reticleGlow, cx - 30, cy, cx - 10, cy);
        g.DrawLine(reticleGlow, cx + 10, cy, cx + 30, cy);
        g.DrawLine(reticlePen, cx - 30, cy, cx - 10, cy);
        g.DrawLine(reticlePen, cx + 10, cy, cx + 30, cy);
        g.DrawLine(reticlePen, cx - 10, cy, cx - 10, cy + 6);
        g.DrawLine(reticlePen, cx + 10, cy, cx + 10, cy + 6);
        using SolidBrush dotBrush = new(ModernTheme.AccentAmber);
        g.FillEllipse(dotBrush, cx - 3f, cy - 3f, 6f, 6f);

        // 4. Outer crisp metallic-slate bezel
        using Pen bezel = new(ModernTheme.BorderStrong, 2.2f);
        g.DrawEllipse(bezel, dialRect);

        // 5. Clear Turkish numeric readout strip at bottom
        string readout = string.Create(CultureInfo.InvariantCulture, $"EĞİM {pitchDeg:+0.0;-0.0;0.0}°   ·   YATIŞ {rollDeg:+0.0;-0.0;0.0}°");
        SizeF rSz = g.MeasureString(readout, smallFont);
        g.DrawString(readout, smallFont, muted, (Width - rSz.Width) / 2f, Height - 24);
    }
}
