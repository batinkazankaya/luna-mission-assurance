using System.Drawing.Drawing2D;
using System.Globalization;
using Luna.Core.Models;

namespace Luna.App.Controls;

/// <summary>
/// Built-in real-time 3D software-rendered Model Satellite Digital Twin viewport.
/// Enforces physically accurate flight sequencing:
/// - Idle/Ascent: locked assembly, no parachute, rotors stopped (ascent thruster glow)
/// - ModelDescent (apogee -> ~450m): carrier parachute inflates smoothly, assembly stays locked
/// - Separation (~450m -> ~400m): carrier + parachute smoothly detach from 4-arm payload
/// - PayloadDescent (~400m -> 0m): payload separated with active spinning quad-rotors
/// - Recovery (0m): landed on ground pad, rotors stopped, recovery beacon active
/// </summary>
internal sealed class DigitalTwin3DControl : Control
{
    private readonly record struct Vec3(double X, double Y, double Z);

    private readonly record struct FaceQuad(
        Vec3 A,
        Vec3 B,
        Vec3 C,
        Vec3 D,
        Color BaseColor,
        Color EdgeColor);

    private double pitchDeg;
    private double rollDeg;
    private double yawDeg;
    private double altitudeM;
    private double maxAltitudeM = 650.0;
    private double phaseProgress;
    private double rotorSpinAngle;
    private SatelliteState flightState = SatelliteState.Idle;
    private bool hasAnomaly;
    private string anomalyText = string.Empty;

    // Interactive orbit camera angles (drag with mouse)
    private double camYawDeg = 28.0;
    private double camPitchDeg = 22.0;
    private bool dragging;
    private Point lastMouse;

    public DigitalTwin3DControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = ModernTheme.BgCard;
        Cursor = Cursors.SizeAll;
    }

    public void UpdateTelemetry(
        double pitch,
        double roll,
        double yaw,
        double altitude,
        double peakAltitude,
        SatelliteState state,
        double normalizedPhaseProgress,
        bool anomalous,
        string statusMessage)
    {
        pitchDeg = pitch;
        rollDeg = roll;
        yawDeg = yaw;
        altitudeM = altitude;
        maxAltitudeM = Math.Max(50.0, peakAltitude);
        flightState = state;
        phaseProgress = Math.Clamp(normalizedPhaseProgress, 0.0, 1.0);
        hasAnomaly = anomalous;
        anomalyText = statusMessage;

        // Only spin payload quad-rotors once separation begins and before touchdown
        if (state == SatelliteState.Separation)
        {
            rotorSpinAngle = (rotorSpinAngle + (10.0 + (26.0 * phaseProgress))) % 360.0;
        }
        else if (state == SatelliteState.PayloadDescent)
        {
            rotorSpinAngle = (rotorSpinAngle + 38.0) % 360.0;
        }

        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            dragging = true;
            lastMouse = e.Location;
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragging)
        {
            camYawDeg += (e.X - lastMouse.X) * 0.55;
            camPitchDeg = Math.Clamp(camPitchDeg + ((e.Y - lastMouse.Y) * 0.45), -70.0, 75.0);
            lastMouse = e.Location;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        dragging = false;
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        Rectangle bounds = new(0, 0, Width, Height);
        using (LinearGradientBrush bg = new(
            bounds,
            Color.FromArgb(9, 12, 20),
            Color.FromArgb(14, 22, 38),
            LinearGradientMode.Vertical))
        {
            g.FillRectangle(bg, bounds);
        }

        DrawSpaceBackdrop(g);

        if (Width < 120 || Height < 120)
        {
            return;
        }

        float cx = (Width - 52) / 2f;
        float cy = Height * 0.55f;
        double scale = Math.Min(Width - 90, Height - 80) * 0.27;

        // 1. Reference horizon / landing pad grid
        DrawReferenceGrid(g, cx, cy, scale);

        // 2. Compute physically accurate stage parameters
        bool isAscent = flightState == SatelliteState.Ascent;
        bool isModelDescent = flightState == SatelliteState.ModelDescent;
        bool isSeparating = flightState == SatelliteState.Separation;
        bool isPayloadDescent = flightState == SatelliteState.PayloadDescent;
        bool isRecovery = flightState == SatelliteState.Recovery;

        // Parachute inflates smoothly at start of ModelDescent (apogee) and stays open on Carrier during Separation
        bool showCarrierParachute = isModelDescent || isSeparating;
        double parachuteScale = isModelDescent
            ? Math.Clamp(0.25 + (phaseProgress * 2.5), 0.25, 1.0) // Smooth bloom right after apogee
            : (isSeparating ? 1.0 : 0.0);

        // Carrier lifts smoothly upward/away from the 4-arm Payload ONLY during Separation (~450m -> 400m)
        bool showCarrier = !isPayloadDescent && !isRecovery;
        double carrierLift = isSeparating ? (0.15 + (phaseProgress * 1.15)) : 0.0;

        // Payload quad-arms fold out / rotors spin during Separation & PayloadDescent
        bool rotorsActive = isSeparating || isPayloadDescent;
        double armDeploy = (isSeparating || isPayloadDescent || isRecovery) ? 1.0 : 0.0;

        List<FaceQuad> faces = new(160);

        Color payloadBusColor = hasAnomaly ? Color.FromArgb(190, 52, 74) : Color.FromArgb(46, 98, 198);
        Color payloadAccent = hasAnomaly ? ModernTheme.AccentCoral : ModernTheme.AccentPrimaryHover;
        Color carrierColor = Color.FromArgb(72, 86, 116);
        Color armColor = Color.FromArgb(182, 76, 62);

        // Core Payload Cylinder (4-arm active Model Satellite — centered in viewport)
        AddCylinder(faces, yBottom: -0.42, yTop: 0.12, radius: 0.34, segments: 14, payloadBusColor, payloadAccent);

        // Upper Carrier Shell (locked right on top of payload during Idle/Ascent/ModelDescent; detaches upward in Separation)
        if (showCarrier)
        {
            AddCylinder(
                faces,
                yBottom: 0.14 + carrierLift,
                yTop: 0.56 + carrierLift,
                radius: 0.38,
                segments: 14,
                carrierColor,
                Color.FromArgb(135, 152, 185));
        }

        // Carrier Parachute Canopy (ONLY opens at apogee ModelDescent & carries detached carrier away during Separation)
        if (showCarrierParachute && parachuteScale > 0.05)
        {
            double canopyRim = 1.08 + carrierLift;
            double canopyApex = canopyRim + (0.50 * parachuteScale);
            AddParachuteCanopy(faces, canopyRim, canopyApex, 0.90 * parachuteScale, segments: 12);
        }

        // 4 Quad-Rotor Arms (deployed on payload after separation; stowed tightly inside fairing before separation)
        (double X, double Z)[] hubs = { (0.96, 0.0), (-0.96, 0.0), (0.0, 0.96), (0.0, -0.96) };
        if (armDeploy > 0.1)
        {
            AddBox(faces, 0.32, 0.96, -0.10, -0.01, -0.05, 0.05, armColor, Color.FromArgb(220, 110, 95));
            AddBox(faces, -0.96, -0.32, -0.10, -0.01, -0.05, 0.05, armColor, Color.FromArgb(220, 110, 95));
            AddBox(faces, -0.05, 0.05, -0.10, -0.01, 0.32, 0.96, armColor, Color.FromArgb(220, 110, 95));
            AddBox(faces, -0.05, 0.05, -0.10, -0.01, -0.96, -0.32, armColor, Color.FromArgb(220, 110, 95));

            foreach ((double hx, double hz) in hubs)
            {
                AddBox(faces, hx - 0.07, hx + 0.07, -0.14, 0.06, hz - 0.07, hz + 0.07, Color.FromArgb(35, 42, 58), ModernTheme.AccentSky);
            }
        }

        // Depth-sort and shade all 3D polygons (painter's algorithm)
        Vec3 lightDir = Normalize(new Vec3(0.45, 0.80, -0.55));
        List<(double Depth, PointF[] Poly, Color Fill, Color Edge)> projected = new(faces.Count);

        foreach (FaceQuad f in faces)
        {
            Vec3 a = TransformBodyAndCamera(f.A);
            Vec3 b = TransformBodyAndCamera(f.B);
            Vec3 c = TransformBodyAndCamera(f.C);
            Vec3 d = TransformBodyAndCamera(f.D);

            double avgZ = (a.Z + b.Z + c.Z + d.Z) * 0.25;
            Vec3 u = new(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
            Vec3 v = new(c.X - a.X, c.Y - a.Y, c.Z - a.Z);
            Vec3 normal = Normalize(new Vec3(
                (u.Y * v.Z) - (u.Z * v.Y),
                (u.Z * v.X) - (u.X * v.Z),
                (u.X * v.Y) - (u.Y * v.X)));

            double diffuse = Math.Max(0.28, Math.Abs(Dot(normal, lightDir)));
            Color shaded = Shade(f.BaseColor, diffuse);

            PointF[] poly =
            {
                Project(a, cx, cy, scale),
                Project(b, cx, cy, scale),
                Project(c, cx, cy, scale),
                Project(d, cx, cy, scale)
            };
            projected.Add((avgZ, poly, shaded, f.EdgeColor));
        }

        projected.Sort((lhs, rhs) => rhs.Depth.CompareTo(lhs.Depth));
        foreach ((_, PointF[] poly, Color fill, Color edge) in projected)
        {
            using SolidBrush br = new(fill);
            using Pen pen = new(Color.FromArgb(145, edge), 1f);
            g.FillPolygon(br, poly);
            g.DrawPolygon(pen, poly);
        }

        // 3. Draw stage-specific visual effects (thruster plume, shroud lines, separation indicator, rotors, antenna)
        DrawStageEffects(
            g,
            hubs,
            cx,
            cy,
            scale,
            isAscent,
            showCarrierParachute,
            parachuteScale,
            isSeparating,
            carrierLift,
            armDeploy > 0.1,
            rotorsActive,
            isRecovery);

        // 4. Axis triad, altitude gauge & accurate status HUD
        DrawAxisTriad(g, 56, Height - 52);
        DrawAltitudeGauge(g);
        DrawHudOverlay(g);
    }

    private void DrawSpaceBackdrop(Graphics g)
    {
        using SolidBrush starBright = new(Color.FromArgb(150, 226, 232, 240));
        using SolidBrush starDim = new(Color.FromArgb(75, 148, 163, 184));
        for (int i = 0; i < 48; i++)
        {
            int sx = ((i * 173) + 37) % Math.Max(1, Width - 48);
            int sy = ((i * 97) + 29) % Math.Max(1, (int)(Height * 0.72));
            g.FillEllipse(i % 3 == 0 ? starBright : starDim, sx, sy, i % 5 == 0 ? 2.2f : 1.4f, i % 5 == 0 ? 2.2f : 1.4f);
        }

        using Pen limbGlow = new(Color.FromArgb(42, 59, 130, 246), 12f);
        g.DrawArc(limbGlow, -Width * 0.35f, Height - 48, Width * 1.7f, 220, 195, 150);
    }

    private void DrawReferenceGrid(Graphics g, float cx, float cy, double scale)
    {
        using Pen gridPen = new(Color.FromArgb(30, 59, 130, 246), 1f);
        const double yFloor = -1.20;
        for (int i = -3; i <= 3; i++)
        {
            double v = i * 0.55;
            PointF p1 = Project(TransformCameraOnly(new Vec3(v, yFloor, -1.65)), cx, cy, scale);
            PointF p2 = Project(TransformCameraOnly(new Vec3(v, yFloor, 1.65)), cx, cy, scale);
            g.DrawLine(gridPen, p1, p2);

            PointF q1 = Project(TransformCameraOnly(new Vec3(-1.65, yFloor, v)), cx, cy, scale);
            PointF q2 = Project(TransformCameraOnly(new Vec3(1.65, yFloor, v)), cx, cy, scale);
            g.DrawLine(gridPen, q1, q2);
        }

        if (hasAnomaly)
        {
            using Pen warnRing = new(Color.FromArgb(165, ModernTheme.AccentCoral), 2f) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(warnRing, cx - 150, cy - 110, 300, 220);
        }
    }

    private void DrawStageEffects(
        Graphics g,
        (double X, double Z)[] hubs,
        float cx,
        float cy,
        double scale,
        bool isAscent,
        bool showParachute,
        double parachuteScale,
        bool isSeparating,
        double carrierLift,
        bool armsVisible,
        bool rotorsActive,
        bool isRecovery)
    {
        // Rocket ascent thruster plume under tail ONLY during Ascent
        if (isAscent)
        {
            PointF tail = Project(TransformBodyAndCamera(new Vec3(0, -0.44, 0)), cx, cy, scale);
            PointF tip = Project(TransformBodyAndCamera(new Vec3(0, -1.08, 0)), cx, cy, scale);
            PointF left = Project(TransformBodyAndCamera(new Vec3(-0.18, -0.44, 0)), cx, cy, scale);
            PointF right = Project(TransformBodyAndCamera(new Vec3(0.18, -0.44, 0)), cx, cy, scale);
            using SolidBrush outerFlame = new(Color.FromArgb(170, 245, 158, 11));
            using SolidBrush innerFlame = new(Color.FromArgb(220, 147, 197, 253));
            g.FillPolygon(outerFlame, new[] { left, right, tip });
            PointF innerTip = Project(TransformBodyAndCamera(new Vec3(0, -0.82, 0)), cx, cy, scale);
            g.FillPolygon(innerFlame, new[] { left, right, innerTip });
        }

        // Parachute shroud lines attached strictly to the top of the Carrier
        if (showParachute && parachuteScale > 0.05)
        {
            PointF harness = Project(TransformBodyAndCamera(new Vec3(0, 0.56 + carrierLift, 0)), cx, cy, scale);
            using Pen shroudPen = new(Color.FromArgb(160, 203, 213, 225), 1.15f);
            double rimR = 0.90 * parachuteScale;
            double rimY = 1.08 + carrierLift;
            for (int i = 0; i < 6; i++)
            {
                double a = i * (2.0 * Math.PI / 6.0);
                PointF rimPt = Project(TransformBodyAndCamera(new Vec3(rimR * Math.Cos(a), rimY, rimR * Math.Sin(a))), cx, cy, scale);
                g.DrawLine(shroudPen, harness, rimPt);
            }
        }

        // Separation release indicator between Payload and ascending Carrier
        if (isSeparating)
        {
            PointF payloadTop = Project(TransformBodyAndCamera(new Vec3(0, 0.12, 0)), cx, cy, scale);
            PointF carrierBot = Project(TransformBodyAndCamera(new Vec3(0, 0.14 + carrierLift, 0)), cx, cy, scale);
            using Pen sepPen = new(ModernTheme.AccentAmber, 1.8f) { DashStyle = DashStyle.Dot };
            g.DrawLine(sepPen, payloadTop, carrierBot);
            using SolidBrush spark = new(ModernTheme.AccentAmber);
            g.FillEllipse(spark, payloadTop.X - 4, payloadTop.Y - 4, 8, 8);
        }

        // Quad-rotors on the Payload (visible after separation; spinning ONLY in Separation/PayloadDescent)
        if (armsVisible)
        {
            double rad = rotorSpinAngle * Math.PI / 180.0;
            double dx = Math.Cos(rad) * 0.29;
            double dz = Math.Sin(rad) * 0.29;

            using Pen bladePen = new(rotorsActive ? Color.FromArgb(235, 241, 245, 249) : ModernTheme.TextMuted, 2.3f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            using Pen discPen = new(Color.FromArgb(rotorsActive ? 105 : 28, ModernTheme.AccentSky), 1.2f);

            foreach ((double hx, double hz) in hubs)
            {
                PointF b1 = Project(TransformBodyAndCamera(new Vec3(hx - dx, 0.08, hz - dz)), cx, cy, scale);
                PointF b2 = Project(TransformBodyAndCamera(new Vec3(hx + dx, 0.08, hz + dz)), cx, cy, scale);
                g.DrawLine(bladePen, b1, b2);

                if (rotorsActive)
                {
                    PointF[] ring = new PointF[16];
                    for (int k = 0; k < 16; k++)
                    {
                        double a = k * (2.0 * Math.PI / 16.0);
                        ring[k] = Project(TransformBodyAndCamera(new Vec3(hx + (0.29 * Math.Cos(a)), 0.08, hz + (0.29 * Math.Sin(a)))), cx, cy, scale);
                    }

                    g.DrawPolygon(discPen, ring);
                }
            }
        }

        // Top LoRa antenna & telemetry beacon
        double antStart = isRecovery || (!showParachute && !isSeparating && armsVisible) ? 0.12 : (0.56 + carrierLift);
        PointF antBase = Project(TransformBodyAndCamera(new Vec3(0, antStart, 0)), cx, cy, scale);
        PointF antTip = Project(TransformBodyAndCamera(new Vec3(0, antStart + 0.36, 0)), cx, cy, scale);
        using Pen antPen = new(ModernTheme.AccentPrimaryHover, 1.8f);
        g.DrawLine(antPen, antBase, antTip);
        using SolidBrush tipDot = new(hasAnomaly ? ModernTheme.AccentCoral : ModernTheme.StatusOk);
        g.FillEllipse(tipDot, antTip.X - 3.5f, antTip.Y - 3.5f, 7f, 7f);
    }

    private void DrawAxisTriad(Graphics g, float originX, float originY)
    {
        const double len = 28.0;
        (Vec3 Dir, Color Col, string Label)[] axes =
        {
            (new Vec3(1, 0, 0), ModernTheme.AccentCoral, "X"),
            (new Vec3(0, 1, 0), ModernTheme.StatusOk, "Y"),
            (new Vec3(0, 0, 1), ModernTheme.AccentPrimaryHover, "Z")
        };

        using Font font = new("Segoe UI Semibold", 8f);
        foreach ((Vec3 dir, Color col, string label) in axes)
        {
            Vec3 r = TransformBodyAndCamera(dir);
            float ex = originX + (float)(r.X * len);
            float ey = originY - (float)(r.Y * len);
            using Pen p = new(col, 1.8f);
            using SolidBrush br = new(col);
            g.DrawLine(p, originX, originY, ex, ey);
            g.DrawString(label, font, br, ex + 2, ey - 6);
        }
    }

    private void DrawAltitudeGauge(Graphics g)
    {
        int x = Width - 38;
        int top = 46;
        int h = Math.Max(80, Height - 84);

        using SolidBrush track = new(ModernTheme.BgElevated);
        using GraphicsPath trackPath = ModernTheme.CreateRoundedRect(new Rectangle(x, top, 12, h), 6);
        g.FillPath(track, trackPath);

        double ratio = Math.Clamp(altitudeM / maxAltitudeM, 0.0, 1.0);
        int fillH = Math.Max(8, (int)(h * ratio));
        int fillY = top + h - fillH;
        using SolidBrush fill = new(hasAnomaly ? ModernTheme.AccentCoral : ModernTheme.AccentPrimary);
        using GraphicsPath fillPath = ModernTheme.CreateRoundedRect(new Rectangle(x, fillY, 12, fillH), 6);
        g.FillPath(fill, fillPath);

        using Font f = new("Segoe UI Semibold", 8f);
        using SolidBrush muted = new(ModernTheme.TextSecondary);
        using SolidBrush ink = new(ModernTheme.TextPrimary);
        g.DrawString("ALT", f, muted, x - 5, top - 20);
        g.DrawString(
            string.Create(CultureInfo.InvariantCulture, $"{altitudeM:F0}m"),
            f,
            ink,
            x - 16,
            top + h + 6);
    }

    private void DrawHudOverlay(Graphics g)
    {
        using Font badgeFont = new("Segoe UI Semibold", 8.5f);
        using Font hintFont = new("Segoe UI", 8f);

        string phaseDesc = flightState switch
        {
            SatelliteState.Idle => "HAZIRLIK · Kilitli (Yerde)",
            SatelliteState.Ascent => "YÜKSELME · Roket Tırmanışı (Paraşüt Kapalı)",
            SatelliteState.ModelDescent => "İNİŞ · Taşıyıcı Paraşütü Açık (Kilitli İniş)",
            SatelliteState.Separation => "AYRILMA (~400m) · Taşıyıcı ve Görev Yükü Ayrılıyor",
            SatelliteState.PayloadDescent => "GÖREV YÜKÜ İNİŞİ · Aktif Pervaneler Devrede",
            SatelliteState.Recovery => "KURTARMA · İniş Tamamlandı (Motorlar Durdu)",
            _ => flightState.ToString()
        };

        Color dotColor = hasAnomaly ? ModernTheme.AccentCoral : ModernTheme.StatusOk;
        string statusText = hasAnomaly ? $"ANOMALİ: {anomalyText}" : phaseDesc;

        using SolidBrush pillBg = new(Color.FromArgb(195, 18, 22, 34));
        using Pen pillBorder = new(hasAnomaly ? ModernTheme.AccentCoral : ModernTheme.BorderStrong, 1f);
        Size textSz = TextRenderer.MeasureText(statusText, badgeFont);
        Rectangle pillRect = new(14, 12, Math.Min(Width - 78, textSz.Width + 34), 28);
        using GraphicsPath p = ModernTheme.CreateRoundedRect(pillRect, 8);
        g.FillPath(pillBg, p);
        g.DrawPath(pillBorder, p);

        using SolidBrush dot = new(dotColor);
        g.FillEllipse(dot, pillRect.X + 10, pillRect.Y + 10, 8, 8);
        TextRenderer.DrawText(
            g,
            statusText,
            badgeFont,
            new Rectangle(pillRect.X + 24, pillRect.Y, pillRect.Width - 28, pillRect.Height),
            ModernTheme.TextPrimary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        using SolidBrush hintBrush = new(ModernTheme.TextMuted);
        g.DrawString("Kamerayı döndürmek için sürükleyin", hintFont, hintBrush, 102, Height - 26);
    }

    private Vec3 TransformBodyAndCamera(Vec3 p)
    {
        Vec3 r = RotateZ(p, -rollDeg);
        r = RotateX(r, pitchDeg);
        r = RotateY(r, yawDeg);
        return TransformCameraOnly(r);
    }

    private Vec3 TransformCameraOnly(Vec3 p)
    {
        Vec3 r = RotateY(p, camYawDeg);
        r = RotateX(r, camPitchDeg);
        return r;
    }

    private static PointF Project(Vec3 p, float cx, float cy, double scale)
    {
        const double camDist = 5.4;
        double factor = camDist / Math.Max(1.2, camDist + p.Z);
        return new PointF(
            cx + (float)(p.X * scale * factor),
            cy - (float)(p.Y * scale * factor));
    }

    private static Vec3 RotateX(Vec3 p, double deg)
    {
        double a = deg * Math.PI / 180.0;
        double c = Math.Cos(a);
        double s = Math.Sin(a);
        return new Vec3(p.X, (p.Y * c) - (p.Z * s), (p.Y * s) + (p.Z * c));
    }

    private static Vec3 RotateY(Vec3 p, double deg)
    {
        double a = deg * Math.PI / 180.0;
        double c = Math.Cos(a);
        double s = Math.Sin(a);
        return new Vec3((p.X * c) + (p.Z * s), p.Y, (-p.X * s) + (p.Z * c));
    }

    private static Vec3 RotateZ(Vec3 p, double deg)
    {
        double a = deg * Math.PI / 180.0;
        double c = Math.Cos(a);
        double s = Math.Sin(a);
        return new Vec3((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c), p.Z);
    }

    private static Vec3 Normalize(Vec3 v)
    {
        double len = Math.Sqrt((v.X * v.X) + (v.Y * v.Y) + (v.Z * v.Z));
        return len < 1e-9 ? new Vec3(0, 1, 0) : new Vec3(v.X / len, v.Y / len, v.Z / len);
    }

    private static double Dot(Vec3 a, Vec3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    private static Color Shade(Color baseColor, double factor)
    {
        return Color.FromArgb(
            Math.Clamp((int)(baseColor.R * factor), 0, 255),
            Math.Clamp((int)(baseColor.G * factor), 0, 255),
            Math.Clamp((int)(baseColor.B * factor), 0, 255));
    }

    private static void AddCylinder(
        List<FaceQuad> faces,
        double yBottom,
        double yTop,
        double radius,
        int segments,
        Color bodyColor,
        Color edgeColor)
    {
        for (int i = 0; i < segments; i++)
        {
            double a0 = i * (2.0 * Math.PI / segments);
            double a1 = (i + 1) * (2.0 * Math.PI / segments);
            double x0 = radius * Math.Cos(a0);
            double z0 = radius * Math.Sin(a0);
            double x1 = radius * Math.Cos(a1);
            double z1 = radius * Math.Sin(a1);

            faces.Add(new FaceQuad(
                new Vec3(x0, yBottom, z0),
                new Vec3(x1, yBottom, z1),
                new Vec3(x1, yTop, z1),
                new Vec3(x0, yTop, z0),
                bodyColor,
                edgeColor));

            faces.Add(new FaceQuad(
                new Vec3(0, yTop, 0),
                new Vec3(x0, yTop, z0),
                new Vec3(x1, yTop, z1),
                new Vec3(0, yTop, 0),
                Shade(bodyColor, 1.15),
                edgeColor));
        }
    }

    private static void AddParachuteCanopy(
        List<FaceQuad> faces,
        double yRim,
        double yApex,
        double radius,
        int segments)
    {
        double yMid = yRim + ((yApex - yRim) * 0.58);
        double rMid = radius * 0.72;
        Color panelA = Color.FromArgb(224, 90, 56);
        Color panelB = Color.FromArgb(226, 232, 240);

        for (int i = 0; i < segments; i++)
        {
            double a0 = i * (2.0 * Math.PI / segments);
            double a1 = (i + 1) * (2.0 * Math.PI / segments);
            Color panelCol = (i % 2 == 0) ? panelA : panelB;
            Color edgeCol = Color.FromArgb(120, 248, 250, 252);

            Vec3 r0 = new(radius * Math.Cos(a0), yRim, radius * Math.Sin(a0));
            Vec3 r1 = new(radius * Math.Cos(a1), yRim, radius * Math.Sin(a1));
            Vec3 m0 = new(rMid * Math.Cos(a0), yMid, rMid * Math.Sin(a0));
            Vec3 m1 = new(rMid * Math.Cos(a1), yMid, rMid * Math.Sin(a1));
            Vec3 apex = new(0, yApex, 0);

            faces.Add(new FaceQuad(r0, r1, m1, m0, panelCol, edgeCol));
            faces.Add(new FaceQuad(m0, m1, apex, m0, Shade(panelCol, 1.08), edgeCol));
        }
    }

    private static void AddBox(
        List<FaceQuad> faces,
        double x0,
        double x1,
        double y0,
        double y1,
        double z0,
        double z1,
        Color bodyColor,
        Color edgeColor)
    {
        faces.Add(new FaceQuad(new Vec3(x0, y1, z0), new Vec3(x1, y1, z0), new Vec3(x1, y1, z1), new Vec3(x0, y1, z1), bodyColor, edgeColor));
        faces.Add(new FaceQuad(new Vec3(x0, y0, z1), new Vec3(x1, y0, z1), new Vec3(x1, y0, z0), new Vec3(x0, y0, z0), Shade(bodyColor, 0.7), edgeColor));
        faces.Add(new FaceQuad(new Vec3(x0, y0, z1), new Vec3(x1, y0, z1), new Vec3(x1, y1, z1), new Vec3(x0, y1, z1), bodyColor, edgeColor));
        faces.Add(new FaceQuad(new Vec3(x1, y0, z0), new Vec3(x0, y0, z0), new Vec3(x0, y1, z0), new Vec3(x1, y1, z0), Shade(bodyColor, 0.85), edgeColor));
        faces.Add(new FaceQuad(new Vec3(x1, y0, z1), new Vec3(x1, y0, z0), new Vec3(x1, y1, z0), new Vec3(x1, y1, z1), Shade(bodyColor, 0.9), edgeColor));
        faces.Add(new FaceQuad(new Vec3(x0, y0, z0), new Vec3(x0, y0, z1), new Vec3(x0, y1, z1), new Vec3(x0, y1, z0), Shade(bodyColor, 0.8), edgeColor));
    }
}
