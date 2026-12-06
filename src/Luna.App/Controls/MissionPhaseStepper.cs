using System.Drawing.Drawing2D;
using Luna.Core.Models;

namespace Luna.App.Controls;

/// <summary>
/// Live aerospace flight phase progress stepper (IDLE -> ASCENT -> DESCENT -> SEPARATION -> PAYLOAD -> RECOVERY).
/// </summary>
internal sealed class MissionPhaseStepper : Control
{
    private static readonly (SatelliteState State, string Label)[] Phases =
    {
        (SatelliteState.Idle, "HAZIRLIK"),
        (SatelliteState.Ascent, "YÜKSELME"),
        (SatelliteState.ModelDescent, "İNİŞ"),
        (SatelliteState.Separation, "AYRILMA"),
        (SatelliteState.PayloadDescent, "GÖREV YÜKÜ"),
        (SatelliteState.Recovery, "KURTARMA")
    };

    private SatelliteState currentState = SatelliteState.Idle;
    private bool hasAnomaly;

    public MissionPhaseStepper()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Height = 52;
        BackColor = ModernTheme.BgWindow;
    }

    public void SetPhase(SatelliteState state, bool anomalous)
    {
        currentState = state;
        hasAnomaly = anomalous;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(ModernTheme.BgWindow);

        Rectangle card = new(0, 0, Width - 1, Height - 1);
        if (card.Width < 120 || card.Height < 20)
        {
            return;
        }

        using GraphicsPath cardPath = ModernTheme.CreateRoundedRect(card, 10);
        using SolidBrush bg = new(ModernTheme.BgCard);
        using Pen border = new(ModernTheme.BorderSubtle, 1f);
        g.FillPath(bg, cardPath);
        g.DrawPath(border, cardPath);

        int activeIdx = Array.FindIndex(Phases, p => p.State == currentState);
        if (activeIdx < 0)
        {
            activeIdx = 0;
        }

        int padX = 56;
        int span = Math.Max(40, Width - (padX * 2));
        float stepW = span / (float)(Phases.Length - 1);
        float cy = 19f;

        // Connecting progress rail
        using Pen inactiveLine = new(ModernTheme.BorderStrong, 2.5f);
        g.DrawLine(inactiveLine, padX, cy, Width - padX, cy);

        if (activeIdx > 0)
        {
            using Pen activeLine = new(hasAnomaly ? ModernTheme.AccentCoral : ModernTheme.AccentPrimary, 2.8f);
            g.DrawLine(activeLine, padX, cy, padX + (activeIdx * stepW), cy);
        }

        using Font activeFont = new("Segoe UI Semibold", 8f);
        using Font normalFont = new("Segoe UI", 7.75f);

        for (int i = 0; i < Phases.Length; i++)
        {
            float cx = padX + (i * stepW);
            bool completed = i < activeIdx;
            bool active = i == activeIdx;

            Color nodeColor = active
                ? (hasAnomaly ? ModernTheme.AccentCoral : ModernTheme.AccentPrimary)
                : (completed ? ModernTheme.AccentPrimaryHover : ModernTheme.BgElevated);

            if (active)
            {
                using SolidBrush halo = new(Color.FromArgb(65, nodeColor));
                g.FillEllipse(halo, cx - 10, cy - 10, 20, 20);
            }

            using SolidBrush nodeBrush = new(nodeColor);
            using Pen nodeRing = new(active || completed ? nodeColor : ModernTheme.BorderStrong, 1.5f);
            g.FillEllipse(nodeBrush, cx - 5.5f, cy - 5.5f, 11f, 11f);
            g.DrawEllipse(nodeRing, cx - 5.5f, cy - 5.5f, 11f, 11f);

            if (active)
            {
                using SolidBrush centerDot = new(Color.White);
                g.FillEllipse(centerDot, cx - 2.5f, cy - 2.5f, 5f, 5f);
            }

            string label = Phases[i].Label;
            Font f = active ? activeFont : normalFont;
            Color textColor = active
                ? ModernTheme.TextPrimary
                : (completed ? ModernTheme.TextSecondary : ModernTheme.TextMuted);
            SizeF sz = g.MeasureString(label, f);
            using SolidBrush textBrush = new(textColor);
            g.DrawString(label, f, textBrush, cx - (sz.Width / 2f), cy + 10f);
        }
    }
}
