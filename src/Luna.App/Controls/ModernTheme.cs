using System.Drawing.Drawing2D;

namespace Luna.App.Controls;

/// <summary>
/// Carbon Graphite &amp; Electric Cobalt aerospace palette (SpaceX / Linear inspired).
/// </summary>
internal static class ModernTheme
{
    // Pure neutral carbon-graphite surfaces
    public static readonly Color BgWindow = Color.FromArgb(9, 10, 15);        // #090A0F
    public static readonly Color BgSidebar = Color.FromArgb(13, 15, 22);      // #0D0F16
    public static readonly Color BgCard = Color.FromArgb(18, 21, 30);         // #12151E
    public static readonly Color BgElevated = Color.FromArgb(26, 30, 43);     // #1A1E2B
    public static readonly Color BgHover = Color.FromArgb(34, 40, 56);        // #222838
    public static readonly Color BorderSubtle = Color.FromArgb(35, 40, 56);   // #232838
    public static readonly Color BorderStrong = Color.FromArgb(49, 57, 79);   // #31394F

    // Crisp silver-white typography
    public static readonly Color TextPrimary = Color.FromArgb(248, 250, 252);   // #F8FAFC
    public static readonly Color TextSecondary = Color.FromArgb(156, 163, 175); // #9CA3AF
    public static readonly Color TextMuted = Color.FromArgb(107, 114, 128);     // #6B7280

    // Electric Cobalt primary + Ice / Indigo secondary + refined semantic accents
    public static readonly Color AccentPrimary = Color.FromArgb(59, 130, 246);      // #3B82F6
    public static readonly Color AccentPrimaryHover = Color.FromArgb(96, 165, 250); // #60A5FA
    public static readonly Color AccentPrimaryPress = Color.FromArgb(37, 99, 235);  // #2563EB
    public static readonly Color AccentIndigo = Color.FromArgb(129, 140, 248);      // #818CF8
    public static readonly Color AccentSky = Color.FromArgb(56, 189, 248);          // #38BDF8

    // Semantic status colors (used strictly for pass/warn/fault indicators)
    public static readonly Color StatusOk = Color.FromArgb(16, 185, 129);     // #10B981
    public static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);  // #F59E0B
    public static readonly Color AccentCoral = Color.FromArgb(244, 63, 94);   // #F43F5E

    public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int diameter = Math.Max(2, radius * 2);
        int r = Math.Min(diameter, Math.Min(bounds.Width, bounds.Height));
        GraphicsPath path = new();
        path.AddArc(bounds.X, bounds.Y, r, r, 180, 90);
        path.AddArc(bounds.Right - r, bounds.Y, r, r, 270, 90);
        path.AddArc(bounds.Right - r, bounds.Bottom - r, r, r, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - r, r, r, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void StyleDataGrid(DataGridView grid)
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = BgCard;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(28, 32, 46);
        grid.RowHeadersVisible = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.ColumnHeadersHeight = 40;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowTemplate.Height = 36;

        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgCard,
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(26, 40, 68),
            SelectionForeColor = TextPrimary,
            Padding = new Padding(10, 0, 10, 0),
            Font = new Font("Segoe UI", 9.25f)
        };

        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(21, 25, 36),
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(26, 40, 68),
            SelectionForeColor = TextPrimary,
            Padding = new Padding(10, 0, 10, 0)
        };

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgElevated,
            ForeColor = TextSecondary,
            SelectionBackColor = BgElevated,
            SelectionForeColor = TextSecondary,
            Padding = new Padding(10, 0, 10, 0),
            Font = new Font("Segoe UI Semibold", 8.75f)
        };
    }
}
