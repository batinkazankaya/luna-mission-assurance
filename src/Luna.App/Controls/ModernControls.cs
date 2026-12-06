using System.Drawing.Drawing2D;

namespace Luna.App.Controls;

/// <summary>
/// Clean rounded card container with anti-aliased hairline border.
/// </summary>
internal sealed class RoundedCard : Panel
{
    public int CornerRadius { get; set; } = 12;
    public Color FillColor { get; set; } = ModernTheme.BgCard;
    public Color BorderColor { get; set; } = ModernTheme.BorderSubtle;
    public Color? AccentTopColor { get; set; }

    public RoundedCard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = ModernTheme.BgWindow;
        Padding = new Padding(16);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle rect = new(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 2 || rect.Height <= 2)
        {
            return;
        }

        using GraphicsPath path = ModernTheme.CreateRoundedRect(rect, CornerRadius);
        using SolidBrush fill = new(FillColor);
        using Pen border = new(BorderColor, 1f);
        e.Graphics.FillPath(fill, path);

        if (AccentTopColor.HasValue)
        {
            using SolidBrush bar = new(AccentTopColor.Value);
            e.Graphics.SetClip(path);
            e.Graphics.FillRectangle(bar, 0, 0, Width, 3);
            e.Graphics.ResetClip();
        }

        e.Graphics.DrawPath(border, path);
    }
}

internal enum ButtonVariant
{
    Primary,
    Secondary,
    Ghost,
    SidebarNav
}

/// <summary>
/// Anti-aliased modern button supporting Primary, Secondary, Ghost, and Sidebar Navigation styles.
/// </summary>
internal sealed class ModernButton : Control
{
    private bool isHovered;
    private bool isPressed;
    private bool isActive;
    private ButtonVariant variant = ButtonVariant.Secondary;
    private Color? dotColor;

    public ButtonVariant Variant
    {
        get => variant;
        set
        {
            variant = value;
            Invalidate();
        }
    }

    public bool IsActive
    {
        get => isActive;
        set
        {
            isActive = value;
            Invalidate();
        }
    }

    public Color? StatusDotColor
    {
        get => dotColor;
        set
        {
            dotColor = value;
            Invalidate();
        }
    }

    public ModernButton()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI Semibold", 9.5f);
        Height = 36;
        Width = 132;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        isHovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        isHovered = false;
        isPressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            isPressed = true;
            Invalidate();
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        isPressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        Rectangle rect = new(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 2 || rect.Height <= 2)
        {
            return;
        }

        Color fill;
        Color border;
        Color fg;

        switch (variant)
        {
            case ButtonVariant.Primary:
                fill = isPressed ? ModernTheme.AccentPrimaryPress
                    : (isHovered ? ModernTheme.AccentPrimaryHover : ModernTheme.AccentPrimary);
                border = fill;
                fg = Color.White;
                break;

            case ButtonVariant.SidebarNav:
                fill = isActive ? Color.FromArgb(24, 34, 56)
                    : (isHovered ? Color.FromArgb(20, 24, 36) : Color.Transparent);
                border = isActive ? Color.FromArgb(46, 72, 118) : Color.Transparent;
                fg = isActive ? ModernTheme.TextPrimary : (isHovered ? ModernTheme.TextPrimary : ModernTheme.TextSecondary);
                break;

            case ButtonVariant.Ghost:
                fill = isHovered ? ModernTheme.BgHover : Color.Transparent;
                border = Color.Transparent;
                fg = isActive ? ModernTheme.AccentPrimaryHover : (isHovered ? ModernTheme.TextPrimary : ModernTheme.TextSecondary);
                break;

            default:
                fill = isPressed ? ModernTheme.BgCard
                    : (isHovered ? ModernTheme.BgHover : ModernTheme.BgElevated);
                border = isActive ? ModernTheme.AccentPrimary : ModernTheme.BorderSubtle;
                fg = isActive ? ModernTheme.AccentPrimaryHover : ModernTheme.TextPrimary;
                break;
        }

        using GraphicsPath path = ModernTheme.CreateRoundedRect(rect, 8);
        if (fill != Color.Transparent)
        {
            using SolidBrush fillBrush = new(fill);
            g.FillPath(fillBrush, path);
        }

        if (border != Color.Transparent)
        {
            using Pen borderPen = new(border, 1f);
            g.DrawPath(borderPen, path);
        }

        if (variant == ButtonVariant.SidebarNav && isActive)
        {
            using SolidBrush indicator = new(ModernTheme.AccentPrimary);
            g.FillRectangle(indicator, 0, 8, 3, Height - 16);
        }

        int textOffsetX = 0;
        if (dotColor.HasValue)
        {
            using SolidBrush dotBrush = new(dotColor.Value);
            int dotY = (Height - 8) / 2;
            int dotX = variant == ButtonVariant.SidebarNav ? 14 : 12;
            g.FillEllipse(dotBrush, dotX, dotY, 8, 8);
            textOffsetX = 16;
        }

        Rectangle textRect = variant == ButtonVariant.SidebarNav
            ? new Rectangle(14 + textOffsetX, 0, Width - 20 - textOffsetX, Height)
            : new Rectangle(textOffsetX, 0, Width - textOffsetX, Height);

        TextFormatFlags flags = variant == ButtonVariant.SidebarNav
            ? TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            : TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

        TextRenderer.DrawText(g, Text, Font, textRect, fg, flags);
    }
}

/// <summary>
/// Sleek owner-drawn dark dropdown eliminating bright white legacy WinForms chrome and arrow box.
/// </summary>
internal sealed class DarkComboBox : ComboBox
{
    private const int WmPaint = 0x000F;

    public DarkComboBox()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        BackColor = ModernTheme.BgElevated;
        ForeColor = ModernTheme.TextPrimary;
        ItemHeight = 28;
        Font = new Font("Segoe UI", 9.5f);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WmPaint)
        {
            using Graphics g = Graphics.FromHwnd(Handle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle outer = new(0, 0, Width - 1, Height - 1);
            using Pen borderPen = new(ModernTheme.BorderStrong, 1f);
            using SolidBrush arrowBg = new(ModernTheme.BgElevated);
            g.FillRectangle(arrowBg, Width - 26, 1, 25, Height - 2);
            g.DrawRectangle(borderPen, outer);

            // Draw subtle dark chevron
            int cx = Width - 14;
            int cy = Height / 2;
            using Pen chevronPen = new(ModernTheme.TextSecondary, 1.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(chevronPen, cx - 4, cy - 2, cx, cy + 2);
            g.DrawLine(chevronPen, cx, cy + 2, cx + 4, cy - 2);
        }
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0)
        {
            using SolidBrush emptyBg = new(ModernTheme.BgElevated);
            e.Graphics.FillRectangle(emptyBg, e.Bounds);
            return;
        }

        bool selected = (e.State & DrawItemState.Selected) != 0;
        Color bg = selected ? Color.FromArgb(34, 52, 78) : ModernTheme.BgElevated;
        using SolidBrush bgBrush = new(bg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        string label = Items[e.Index]?.ToString() ?? string.Empty;
        Rectangle textRect = Rectangle.Inflate(e.Bounds, -8, 0);
        TextRenderer.DrawText(
            e.Graphics,
            label,
            Font,
            textRect,
            ModernTheme.TextPrimary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// Sleek custom-painted timeline scrubber replacing the legacy WinForms TrackBar.
/// </summary>
internal sealed class DarkSlider : Control
{
    private int minimum;
    private int maximum = 60;
    private int currentValue;
    private bool dragging;

    public event EventHandler? ValueChangedByUser;

    public int Minimum
    {
        get => minimum;
        set
        {
            minimum = value;
            currentValue = Math.Clamp(currentValue, minimum, Math.Max(minimum, maximum));
            Invalidate();
        }
    }

    public int Maximum
    {
        get => maximum;
        set
        {
            maximum = Math.Max(minimum, value);
            currentValue = Math.Clamp(currentValue, minimum, maximum);
            Invalidate();
        }
    }

    public int Value
    {
        get => currentValue;
        set
        {
            int clamped = Math.Clamp(value, minimum, Math.Max(minimum, maximum));
            if (clamped != currentValue)
            {
                currentValue = clamped;
                Invalidate();
            }
        }
    }

    public DarkSlider()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Height = 28;
        Cursor = Cursors.Hand;
        BackColor = ModernTheme.BgCard;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            dragging = true;
            UpdateFromX(e.X);
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragging)
        {
            UpdateFromX(e.X);
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        dragging = false;
        base.OnMouseUp(e);
    }

    private void UpdateFromX(int x)
    {
        const int pad = 12;
        int trackW = Math.Max(1, Width - (pad * 2));
        double ratio = Math.Clamp((x - pad) / (double)trackW, 0.0, 1.0);
        int next = minimum + (int)Math.Round(ratio * (maximum - minimum));
        if (next != currentValue)
        {
            currentValue = next;
            Invalidate();
            ValueChangedByUser?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        const int pad = 12;
        int cy = Height / 2;
        int trackW = Math.Max(10, Width - (pad * 2));
        double fraction = maximum > minimum ? (currentValue - minimum) / (double)(maximum - minimum) : 0.0;
        int thumbX = pad + (int)(fraction * trackW);

        using SolidBrush trackBrush = new(ModernTheme.BorderSubtle);
        using GraphicsPath trackPath = ModernTheme.CreateRoundedRect(new Rectangle(pad, cy - 3, trackW, 6), 3);
        g.FillPath(trackBrush, trackPath);

        int filledW = Math.Max(6, thumbX - pad);
        using SolidBrush fillBrush = new(ModernTheme.AccentPrimary);
        using GraphicsPath fillPath = ModernTheme.CreateRoundedRect(new Rectangle(pad, cy - 3, filledW, 6), 3);
        g.FillPath(fillBrush, fillPath);

        using SolidBrush glow = new(Color.FromArgb(70, ModernTheme.AccentPrimary));
        g.FillEllipse(glow, thumbX - 10, cy - 10, 20, 20);
        using SolidBrush thumb = new(Color.White);
        using Pen thumbRing = new(ModernTheme.AccentPrimary, 2.5f);
        g.FillEllipse(thumb, thumbX - 6, cy - 6, 12, 12);
        g.DrawEllipse(thumbRing, thumbX - 6, cy - 6, 12, 12);
    }
}

/// <summary>
/// Executive circular donut ring displaying the ISO/IEC 25010 / ECSS-Q-ST-80C Mission Assurance Score.
/// </summary>
internal sealed class ScoreRingControl : Control
{
    private double score;
    private string gradeLabel = "—";

    public ScoreRingControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Size = new Size(124, 124);
        BackColor = ModernTheme.BgCard;
    }

    public void SetScore(double value, string grade)
    {
        score = Math.Clamp(value, 0.0, 100.0);
        gradeLabel = grade;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        int size = Math.Min(Width, Height) - 18;
        if (size < 20)
        {
            return;
        }

        Rectangle arcRect = new((Width - size) / 2, (Height - size) / 2, size, size);
        Color ringColor = score >= 80.0
            ? ModernTheme.AccentPrimary
            : (score >= 65.0 ? ModernTheme.AccentAmber : ModernTheme.AccentCoral);

        using Pen bgPen = new(ModernTheme.BorderSubtle, 9f);
        g.DrawArc(bgPen, arcRect, 0, 360);

        float sweep = (float)(360.0 * (score / 100.0));
        using Pen fgPen = new(ringColor, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(fgPen, arcRect, -90, sweep);

        using Font scoreFont = new("Segoe UI Semibold", 18f);
        using Font subFont = new("Segoe UI", 8.5f);
        using SolidBrush ink = new(ModernTheme.TextPrimary);
        using SolidBrush muted = new(ringColor);

        string scoreText = score.ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
        string shortGrade = gradeLabel.Split(' ')[0];

        using StringFormat center = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(scoreText, scoreFont, ink, new RectangleF(0, (Height / 2f) - 22, Width, 28), center);
        g.DrawString(shortGrade, subFont, muted, new RectangleF(0, (Height / 2f) + 6, Width, 20), center);
    }
}
