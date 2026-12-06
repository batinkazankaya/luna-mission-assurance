using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Text;
using Luna.App.Controls;
using Luna.Core.Assurance;
using Luna.Core.Models;
using Luna.Core.Protocol;
using Luna.Core.Reporting;
using Luna.Core.Simulation;
using Luna.Core.Standards;
using Luna.Core.Validation;

namespace Luna.App;

internal sealed class MissionForm : Form
{
    [DllImport("dwmapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private static readonly MissionScenarioPreset[] Presets = Enum.GetValues<MissionScenarioPreset>();
    private static readonly string[] ScreenTitles =
    {
        "Görev Kontrol · Uzay Kokpiti",
        "3B Dijital İkiz",
        "Hata Enjeksiyonu & Doğrulama",
        "ECSS Güvence & Raporlama",
        "Kod & Standart Denetimi (ISO / MISRA / SBOM)"
    };

    // Top bar & sidebar dynamic labels/controls
    private readonly Label topTitleLabel = new();
    private readonly Label topSubtitleLabel = new();
    private readonly DarkComboBox scenarioPicker = new();
    private readonly ModernButton playPauseButton = new();
    private readonly ModernButton speedButton = new();
    private readonly ModernButton comButton = new();
    private readonly Label sidebarScoreValue = new();
    private readonly Label sidebarScoreGrade = new();

    // Global inline notification/alert strip
    private readonly RoundedCard alertStrip = new();
    private readonly Label alertLabel = new();
    private readonly ModernButton alertActionButton = new();

    // Screen 0: Aerospace Cockpit controls
    private readonly MissionPhaseStepper phaseStepper = new();
    private readonly Label kpiAltitudeMain = new();
    private readonly Label kpiAltitudeSub = new();
    private readonly Label kpiSpeedMain = new();
    private readonly Label kpiSpeedSub = new();
    private readonly Label kpiPowerMain = new();
    private readonly Label kpiPowerSub = new();
    private readonly Label kpiStatusMain = new();
    private readonly Label kpiStatusSub = new();
    private readonly TelemetryChartControl mainAltitudeChart = new();
    private readonly ArtificialHorizonControl pfdHorizon = new();
    private readonly GpsRadarControl gpsRadar = new();
    private readonly RichTextBox commandTerminal = new();
    private readonly Dictionary<string, Label> sensorValueLabels = new(StringComparer.Ordinal);

    // Screen 1: 3D Digital Twin
    private readonly TelemetryChartControl twinProfileChart = new();
    private readonly DigitalTwin3DControl builtIn3DTwin = new();
    private readonly UnityTwinHost unityHost = new();
    private readonly ModernButton unityToggleBtn = new();
    private readonly DarkSlider timelineSlider = new();
    private readonly Label twinTimeLabel = new();
    private readonly Label twinPitchLabel = new();
    private readonly Label twinRollLabel = new();
    private readonly Label twinYawLabel = new();
    private bool usingExternalUnity;

    // Screen 2: Fault injection & validation
    private readonly Dictionary<MissionFaults, ModernButton> faultPills = new();
    private readonly ModernButton anomalyFilterButton = new();
    private readonly Label faultSummaryLabel = new();
    private readonly DataGridView packetsGrid = new();
    private bool showOnlyAnomalies;

    // Screen 3: ECSS Assurance, Score Ring, RTM / FMECA / SPR
    private readonly ScoreRingControl scoreRing = new();
    private readonly Label metricReliability = new();
    private readonly Label metricIntegrity = new();
    private readonly Label metricTimeliness = new();
    private readonly Label metricPlausibility = new();
    private readonly Label metricCoverage = new();
    private readonly ModernButton subTabRtm = new();
    private readonly ModernButton subTabRisk = new();
    private readonly ModernButton subTabSpr = new();
    private readonly ModernButton advanceSprButton = new();
    private readonly DataGridView rtmGrid = new();
    private readonly DataGridView riskGrid = new();
    private readonly DataGridView sprGrid = new();

    // Screen 4: Live Standards, ISO 25010, MISRA-C & CycloneDX SBOM View
    private readonly StandardsAuditView standardsAuditView = new();

    private readonly SpacecraftCommandConsole commandConsole = new();
    private readonly List<ModernButton> navButtons = new();
    private readonly List<Panel> screens = new();

    private readonly System.Windows.Forms.Timer playbackTimer = new() { Interval = 40 }; // Smooth 25 FPS interpolated playback
    private readonly System.Windows.Forms.Timer serialTimer = new() { Interval = 100 };
    private readonly Stopwatch serialClock = new();
    private readonly StringBuilder pendingLine = new();
    private readonly List<TelemetryPacket> liveRecording = new();
    private static readonly double[] SpeedOptions = { 0.5, 1.0, 2.0, 4.0 };
    private int speedOptionIndex = 2; // Default 2x (~30s for 60s flight)
    private double playbackPosition;

    private SerialPort? livePort;
    private bool oversizedLine;
    private int liveReceived;
    private int liveInvalid;
    private bool suppressScenarioEvent;

    private List<TelemetryPacket> currentPackets = new();
    private MissionValidationSummary currentSummary = new();
    private IReadOnlyList<TraceabilityRecord> currentRtm = Array.Empty<TraceabilityRecord>();
    private readonly IReadOnlyList<RiskItem> currentRisks;
    private List<SoftwareProblemReport> currentSprs = new();
    private MissionQualityMetrics currentMetrics = new(0, 0, 0, 0, 0, 0, "—");
    private string currentScenarioName = "Normal";
    private string? customBannerMessage;
    private bool customBannerIsInfo;

    public MissionForm()
    {
        Text = "Luna · Space Mission Assurance Platform";
        Size = new Size(1440, 880);
        MinimumSize = new Size(1160, 740);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = ModernTheme.BgWindow;
        ForeColor = ModernTheme.TextPrimary;
        DoubleBuffered = true;

        ConfigureGrids();

        Panel sidebar = BuildSidebar();
        Panel mainArea = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgWindow };
        Panel topBar = BuildTopBar();
        Panel contentHost = new() { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 16), BackColor = ModernTheme.BgWindow };

        BuildAlertStrip();

        screens.Add(BuildDashboardScreen());
        screens.Add(BuildDigitalTwinScreen());
        screens.Add(BuildValidationScreen());
        screens.Add(BuildAssuranceScreen());
        screens.Add(standardsAuditView);

        foreach (Panel screen in screens)
        {
            contentHost.Controls.Add(screen);
        }

        contentHost.Controls.Add(alertStrip);

        mainArea.Controls.Add(contentHost);
        mainArea.Controls.Add(topBar);

        Controls.Add(mainArea);
        Controls.Add(sidebar);

        playbackTimer.Tick += (_, _) => OnPlaybackTick();
        serialTimer.Tick += (_, _) => ReadSerialData();
        FormClosed += (_, _) =>
        {
            playbackTimer.Stop();
            DisconnectSerial();
            unityHost.StopPlayer();
        };

        HandleCreated += (_, _) =>
        {
            int dark = 1;
            _ = DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        };

        currentRisks = RiskAndSprManager.GetDefaultFmecaRegister();
        PopulateRiskGrid();
        RunVerificationSuite();
        SelectScreen(0);
        SelectAssuranceSubTab(0);
        commandConsole.LogSystemEvent("BOOT_OK", "HAZIR", "Luna Görev Güvence Konsolu başlatıldı (ICD-TEL-01 · CRC-16/CCITT)");
        RefreshCommandTerminal();
        LoadPresetMission(MissionScenarioPreset.Normal, autoPlay: false);
        if (currentPackets.Count > 36)
        {
            timelineSlider.Value = 36;
            DisplayCurrentFrame();
        }
    }

    internal void NavigateForCapture(int screenIndex, MissionScenarioPreset preset, int frameIndex, int subTab = 0)
    {
        LoadPresetMission(preset, autoPlay: false);
        if (currentPackets.Count > 0)
        {
            timelineSlider.Value = Math.Clamp(frameIndex, 0, currentPackets.Count - 1);
            playbackPosition = timelineSlider.Value;
            DisplayCurrentFrame();
        }

        if (screenIndex == 0 && preset == MissionScenarioPreset.Normal)
        {
            commandConsole.SendRhrhrhCode("2B3G");
            RefreshCommandTerminal();
        }

        if (screenIndex == 2 && currentSummary.AnomalousPackets > 0)
        {
            showOnlyAnomalies = true;
            anomalyFilterButton.IsActive = true;
            PopulatePacketsGrid();
        }

        SelectScreen(screenIndex);
        if (screenIndex == 3)
        {
            SelectAssuranceSubTab(subTab);
        }
        else if (screenIndex == 4)
        {
            standardsAuditView.SelectSubTab(subTab);
        }

        PerformLayout();
        Refresh();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            playbackTimer.Dispose();
            serialTimer.Dispose();
            livePort?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void BuildAlertStrip()
    {
        alertStrip.Dock = DockStyle.Top;
        alertStrip.Height = 44;
        alertStrip.Padding = new Padding(14, 6, 12, 6);
        alertStrip.Margin = new Padding(0, 0, 0, 10);
        alertStrip.Visible = false;

        alertLabel.Dock = DockStyle.Fill;
        alertLabel.UseMnemonic = false;
        alertLabel.AutoEllipsis = true;
        alertLabel.ForeColor = ModernTheme.TextPrimary;
        alertLabel.Font = new Font("Segoe UI Semibold", 9f);
        alertLabel.TextAlign = ContentAlignment.MiddleLeft;

        alertActionButton.Text = "Anomalileri İncele →";
        alertActionButton.Dock = DockStyle.Right;
        alertActionButton.Width = 154;
        alertActionButton.Variant = ButtonVariant.Secondary;
        alertActionButton.Click += (_, _) =>
        {
            showOnlyAnomalies = currentSummary.AnomalousPackets > 0;
            anomalyFilterButton.IsActive = showOnlyAnomalies;
            PopulatePacketsGrid();
            SelectScreen(2);
        };

        alertStrip.Controls.Add(alertLabel);
        alertStrip.Controls.Add(alertActionButton);
    }

    private void ConfigureGrids()
    {
        ModernTheme.StyleDataGrid(packetsGrid);
        packetsGrid.Columns.Add("colPkg", "Paket");
        packetsGrid.Columns.Add("colTime", "Zaman");
        packetsGrid.Columns.Add("colRule", "Kural ID");
        packetsGrid.Columns.Add("colReq", "SRS Gereksinim");
        packetsGrid.Columns.Add("colSev", "Şiddet");
        packetsGrid.Columns.Add("colCrc", "CRC-16");
        packetsGrid.Columns.Add("colRes", "Tespit Edilen Durum");
        packetsGrid.Columns[0].FillWeight = 8;
        packetsGrid.Columns[1].FillWeight = 8;
        packetsGrid.Columns[2].FillWeight = 11;
        packetsGrid.Columns[3].FillWeight = 13;
        packetsGrid.Columns[4].FillWeight = 10;
        packetsGrid.Columns[5].FillWeight = 14;
        packetsGrid.Columns[6].FillWeight = 36;

        ModernTheme.StyleDataGrid(rtmGrid);
        rtmGrid.Columns.Add("rId", "Gereksinim");
        rtmGrid.Columns.Add("rTitle", "Tanım");
        rtmGrid.Columns.Add("rStd", "Standart");
        rtmGrid.Columns.Add("rTc", "Test ID");
        rtmGrid.Columns.Add("rObs", "Gözlenen Sonuç");
        rtmGrid.Columns.Add("rPass", "Durum");
        rtmGrid.Columns[0].FillWeight = 13;
        rtmGrid.Columns[1].FillWeight = 32;
        rtmGrid.Columns[2].FillWeight = 18;
        rtmGrid.Columns[3].FillWeight = 9;
        rtmGrid.Columns[4].FillWeight = 18;
        rtmGrid.Columns[5].FillWeight = 10;

        ModernTheme.StyleDataGrid(riskGrid);
        riskGrid.Columns.Add("kId", "Risk ID");
        riskGrid.Columns.Add("kSub", "Alt Sistem");
        riskGrid.Columns.Add("kHaz", "Tehlike Tanımı");
        riskGrid.Columns.Add("kCat", "Kritiklik");
        riskGrid.Columns.Add("kScore", "Skor");
        riskGrid.Columns.Add("kMit", "Azaltma Stratejisi");
        riskGrid.Columns[0].FillWeight = 10;
        riskGrid.Columns[1].FillWeight = 15;
        riskGrid.Columns[2].FillWeight = 31;
        riskGrid.Columns[3].FillWeight = 10;
        riskGrid.Columns[4].FillWeight = 9;
        riskGrid.Columns[5].FillWeight = 25;

        ModernTheme.StyleDataGrid(sprGrid);
        sprGrid.Columns.Add("sId", "SPR ID");
        sprGrid.Columns.Add("sRule", "Kural");
        sprGrid.Columns.Add("sReq", "Gereksinim");
        sprGrid.Columns.Add("sSev", "Şiddet");
        sprGrid.Columns.Add("sDesc", "Açıklama");
        sprGrid.Columns.Add("sAct", "Önerilen Aksiyon");
        sprGrid.Columns.Add("sSt", "Durum");
        sprGrid.Columns[0].FillWeight = 10;
        sprGrid.Columns[1].FillWeight = 8;
        sprGrid.Columns[2].FillWeight = 12;
        sprGrid.Columns[3].FillWeight = 9;
        sprGrid.Columns[4].FillWeight = 24;
        sprGrid.Columns[5].FillWeight = 25;
        sprGrid.Columns[6].FillWeight = 12;
    }

    private Panel BuildSidebar()
    {
        Panel sidebar = new()
        {
            Dock = DockStyle.Left,
            Width = 236,
            BackColor = ModernTheme.BgSidebar,
            Padding = new Padding(16, 18, 16, 16)
        };
        sidebar.Paint += (_, e) =>
        {
            using Pen borderPen = new(ModernTheme.BorderSubtle, 1f);
            e.Graphics.DrawLine(borderPen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
        };

        Panel brandPanel = new() { Dock = DockStyle.Top, Height = 64, BackColor = ModernTheme.BgSidebar };
        brandPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using Pen orbit = new(ModernTheme.AccentPrimary, 2f);
            using SolidBrush core = new(ModernTheme.AccentPrimary);
            e.Graphics.DrawEllipse(orbit, 4, 10, 28, 28);
            e.Graphics.FillEllipse(core, 13, 19, 10, 10);
            e.Graphics.FillEllipse(Brushes.White, 28, 12, 5, 5);
        };
        brandPanel.Controls.Add(new Label
        {
            Text = "LUNA",
            Location = new Point(44, 6),
            AutoSize = true,
            ForeColor = ModernTheme.TextPrimary,
            Font = new Font("Segoe UI", 14.5f, FontStyle.Bold)
        });
        brandPanel.Controls.Add(new Label
        {
            Text = "Mission Assurance · v2.0",
            Location = new Point(45, 31),
            AutoSize = true,
            ForeColor = ModernTheme.TextMuted,
            Font = new Font("Segoe UI", 8.25f)
        });

        Panel navContainer = new() { Dock = DockStyle.Top, Height = 286, BackColor = ModernTheme.BgSidebar, Padding = new Padding(0, 12, 0, 0) };
        Label navHeader = new()
        {
            Text = "E K R A N L A R",
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = ModernTheme.TextMuted,
            Font = new Font("Segoe UI Semibold", 7.75f),
            UseMnemonic = false
        };

        string[] navLabels =
        {
            "Görev Kontrol",
            "3B Dijital İkiz",
            "Hata & Doğrulama",
            "ECSS Güvence & Rapor",
            "Kod & Standart Denetimi"
        };
        for (int i = navLabels.Length - 1; i >= 0; i--)
        {
            int idx = i;
            Panel wrapper = new() { Dock = DockStyle.Top, Height = 44, Padding = new Padding(0, 2, 0, 4), BackColor = ModernTheme.BgSidebar };
            ModernButton btn = new()
            {
                Text = navLabels[i],
                Dock = DockStyle.Fill,
                Variant = ButtonVariant.SidebarNav,
                Font = new Font("Segoe UI Semibold", 9.25f)
            };
            btn.Click += (_, _) => SelectScreen(idx);
            wrapper.Controls.Add(btn);
            navContainer.Controls.Add(wrapper);
            navButtons.Insert(0, btn);
        }

        navContainer.Controls.Add(navHeader);

        Panel bottomPanel = new() { Dock = DockStyle.Bottom, Height = 212, BackColor = ModernTheme.BgSidebar };

        RoundedCard scoreCard = new()
        {
            Dock = DockStyle.Bottom,
            Height = 96,
            BackColor = ModernTheme.BgSidebar,
            FillColor = ModernTheme.BgCard,
            BorderColor = ModernTheme.BorderSubtle,
            Padding = new Padding(14, 10, 14, 10)
        };
        Label scoreTitle = new()
        {
            Text = "ECSS GÜVENCE SKORU",
            Dock = DockStyle.Top,
            Height = 18,
            ForeColor = ModernTheme.TextMuted,
            Font = new Font("Segoe UI Semibold", 7.5f)
        };
        sidebarScoreValue.Dock = DockStyle.Top;
        sidebarScoreValue.Height = 34;
        sidebarScoreValue.ForeColor = ModernTheme.AccentPrimaryHover;
        sidebarScoreValue.Font = new Font("Segoe UI Semibold", 17f);
        sidebarScoreValue.Text = "100 / 100";

        sidebarScoreGrade.Dock = DockStyle.Fill;
        sidebarScoreGrade.ForeColor = ModernTheme.TextSecondary;
        sidebarScoreGrade.Font = new Font("Segoe UI", 8.5f);
        sidebarScoreGrade.Text = "A+ · Uçuşa Hazır";

        scoreCard.Controls.Add(sidebarScoreGrade);
        scoreCard.Controls.Add(sidebarScoreValue);
        scoreCard.Controls.Add(scoreTitle);

        Panel sourceSection = new() { Dock = DockStyle.Top, Height = 108, BackColor = ModernTheme.BgSidebar };
        Label srcHeader = new()
        {
            Text = "V E R İ   K A Y N A Ğ I",
            Dock = DockStyle.Top,
            Height = 22,
            ForeColor = ModernTheme.TextMuted,
            Font = new Font("Segoe UI Semibold", 7.75f)
        };

        ModernButton silBtn = new()
        {
            Text = "SIL CSV Yükle",
            Dock = DockStyle.Top,
            Height = 36,
            Variant = ButtonVariant.Secondary
        };
        silBtn.Click += (_, _) => OpenSilCsvFile();

        Panel spacer = new() { Dock = DockStyle.Top, Height = 8, BackColor = ModernTheme.BgSidebar };

        comButton.Text = "COM / Donanım";
        comButton.Dock = DockStyle.Top;
        comButton.Height = 36;
        comButton.Variant = ButtonVariant.Secondary;
        comButton.StatusDotColor = ModernTheme.TextMuted;
        comButton.Click += (_, _) => OpenComDialog();

        sourceSection.Controls.Add(comButton);
        sourceSection.Controls.Add(spacer);
        sourceSection.Controls.Add(silBtn);
        sourceSection.Controls.Add(srcHeader);

        bottomPanel.Controls.Add(scoreCard);
        bottomPanel.Controls.Add(sourceSection);

        sidebar.Controls.Add(bottomPanel);
        sidebar.Controls.Add(navContainer);
        sidebar.Controls.Add(brandPanel);
        return sidebar;
    }

    private Panel BuildTopBar()
    {
        Panel bar = new()
        {
            Dock = DockStyle.Top,
            Height = 66,
            BackColor = ModernTheme.BgWindow,
            Padding = new Padding(20, 11, 20, 10)
        };
        bar.Paint += (_, e) =>
        {
            using Pen border = new(ModernTheme.BorderSubtle, 1f);
            e.Graphics.DrawLine(border, 0, bar.Height - 1, bar.Width, bar.Height - 1);
        };

        Panel leftTitles = new() { Dock = DockStyle.Left, Width = 420, BackColor = ModernTheme.BgWindow };
        topTitleLabel.Text = ScreenTitles[0];
        topTitleLabel.Location = new Point(0, 0);
        topTitleLabel.AutoSize = true;
        topTitleLabel.UseMnemonic = false;
        topTitleLabel.ForeColor = ModernTheme.TextPrimary;
        topTitleLabel.Font = new Font("Segoe UI Semibold", 13.5f);

        topSubtitleLabel.Text = "Normal · 61 Paket";
        topSubtitleLabel.Location = new Point(1, 25);
        topSubtitleLabel.AutoSize = true;
        topSubtitleLabel.UseMnemonic = false;
        topSubtitleLabel.ForeColor = ModernTheme.TextSecondary;
        topSubtitleLabel.Font = new Font("Segoe UI", 8.5f);

        leftTitles.Controls.Add(topTitleLabel);
        leftTitles.Controls.Add(topSubtitleLabel);

        FlowLayoutPanel rightActions = new()
        {
            Dock = DockStyle.Right,
            Width = 626,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = ModernTheme.BgWindow,
            Padding = new Padding(0, 3, 0, 0)
        };

        ModernButton reportBtn = new()
        {
            Text = "HTML Rapor",
            Size = new Size(104, 36),
            Variant = ButtonVariant.Secondary,
            Margin = new Padding(8, 0, 0, 0)
        };
        reportBtn.Click += (_, _) => SaveHtmlReport();

        speedButton.Text = "Hız: 2x";
        speedButton.Size = new Size(76, 36);
        speedButton.Variant = ButtonVariant.Secondary;
        speedButton.Margin = new Padding(8, 0, 0, 0);
        speedButton.Click += (_, _) => CyclePlaybackSpeed();

        ModernButton resetBtn = new()
        {
            Text = "Baştan",
            Size = new Size(74, 36),
            Variant = ButtonVariant.Secondary,
            Margin = new Padding(8, 0, 0, 0)
        };
        resetBtn.Click += (_, _) =>
        {
            if (livePort != null || currentPackets.Count == 0)
            {
                return;
            }

            playbackPosition = 0.0;
            timelineSlider.Value = 0;
            DisplayCurrentFrame();
            StartSimulationPlayback();
        };

        playPauseButton.Text = "▶  Başlat";
        playPauseButton.Size = new Size(106, 36);
        playPauseButton.Variant = ButtonVariant.Primary;
        playPauseButton.Margin = new Padding(8, 0, 0, 0);
        playPauseButton.Click += (_, _) => TogglePlayback();

        scenarioPicker.Width = 212;
        scenarioPicker.Margin = new Padding(0, 2, 0, 0);
        foreach (MissionScenarioPreset preset in Presets)
        {
            scenarioPicker.Items.Add(MissionSimulator.GetScenarioDisplayName(preset));
        }

        scenarioPicker.Items.Add("Özel / SIL Kaydı");
        scenarioPicker.SelectedIndex = 0;
        scenarioPicker.SelectedIndexChanged += (_, _) =>
        {
            if (!suppressScenarioEvent && scenarioPicker.SelectedIndex >= 0 && scenarioPicker.SelectedIndex < Presets.Length)
            {
                LoadPresetMission(Presets[scenarioPicker.SelectedIndex], autoPlay: false);
            }
        };

        rightActions.Controls.Add(reportBtn);
        rightActions.Controls.Add(speedButton);
        rightActions.Controls.Add(resetBtn);
        rightActions.Controls.Add(playPauseButton);
        rightActions.Controls.Add(scenarioPicker);

        bar.Controls.Add(rightActions);
        bar.Controls.Add(leftTitles);
        return bar;
    }

    private Panel BuildDashboardScreen()
    {
        Panel screen = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgWindow };

        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = ModernTheme.BgWindow };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 102));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        // Row 0: Live Aerospace Flight Phase Stepper
        phaseStepper.Dock = DockStyle.Fill;
        phaseStepper.Margin = new Padding(0, 0, 0, 8);

        // Row 1: 4 Clean KPI cards
        TableLayoutPanel kpiRow = new() { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 0, 0, 10) };
        for (int c = 0; c < 4; c++)
        {
            kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        }

        kpiRow.Controls.Add(CreateKpiCard("İRTİFA (BMP280)", kpiAltitudeMain, kpiAltitudeSub, ModernTheme.AccentPrimary, new Padding(0, 0, 8, 0)), 0, 0);
        kpiRow.Controls.Add(CreateKpiCard("DİKEY HIZ", kpiSpeedMain, kpiSpeedSub, ModernTheme.AccentSky, new Padding(4, 0, 8, 0)), 1, 0);
        kpiRow.Controls.Add(CreateKpiCard("PİL & ORTAM", kpiPowerMain, kpiPowerSub, ModernTheme.BorderStrong, new Padding(4, 0, 8, 0)), 2, 0);
        kpiRow.Controls.Add(CreateKpiCard("DOĞRULAMA & CRC", kpiStatusMain, kpiStatusSub, ModernTheme.StatusOk, new Padding(4, 0, 0, 0)), 3, 0);

        // Row 2: Aerospace Cockpit Hero Row — Altitude Chart (50%) + Artificial Horizon PFD (25%) + GPS Radar (25%)
        TableLayoutPanel cockpitRow = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, 10) };
        cockpitRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        cockpitRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        cockpitRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

        mainAltitudeChart.Dock = DockStyle.Fill;
        mainAltitudeChart.Margin = new Padding(0, 0, 10, 0);

        pfdHorizon.Dock = DockStyle.Fill;
        pfdHorizon.Margin = new Padding(0, 0, 10, 0);

        gpsRadar.Dock = DockStyle.Fill;
        gpsRadar.Margin = Padding.Empty;

        cockpitRow.Controls.Add(mainAltitudeChart, 0, 0);
        cockpitRow.Controls.Add(pfdHorizon, 1, 0);
        cockpitRow.Controls.Add(gpsRadar, 2, 0);

        // Row 3: Interactive STM32 Command Terminal ($CMD -> ACK) (60%) + 17-Field Telemetry Details (40%)
        TableLayoutPanel bottomSplit = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        bottomSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        bottomSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));

        RoundedCard cmdCard = BuildCommandConsoleCard();
        RoundedCard sensorCard = BuildSensorDetailCard();

        bottomSplit.Controls.Add(cmdCard, 0, 0);
        bottomSplit.Controls.Add(sensorCard, 1, 0);

        layout.Controls.Add(phaseStepper, 0, 0);
        layout.Controls.Add(kpiRow, 0, 1);
        layout.Controls.Add(cockpitRow, 0, 2);
        layout.Controls.Add(bottomSplit, 0, 3);
        screen.Controls.Add(layout);
        return screen;
    }

    private RoundedCard BuildCommandConsoleCard()
    {
        RoundedCard card = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 10, 0)
        };

        Panel topRow = new() { Dock = DockStyle.Top, Height = 36, BackColor = ModernTheme.BgCard };
        Label termTitle = new()
        {
            Text = "STM32 Komut & Telemetri ($CMD)",
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            AutoEllipsis = true,
            ForeColor = ModernTheme.TextPrimary,
            Font = new Font("Segoe UI Semibold", 9.5f),
            TextAlign = ContentAlignment.MiddleLeft
        };

        FlowLayoutPanel cmds = new()
        {
            Dock = DockStyle.Right,
            Width = 395,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = ModernTheme.BgCard
        };

        ModernButton injectBtn = new() { Text = "Canlı Arıza", Size = new Size(92, 28), Variant = ButtonVariant.Secondary, Font = new Font("Segoe UI Semibold", 8.25f), Margin = new Padding(6, 2, 0, 0) };
        injectBtn.Click += (_, _) => InjectLiveRuntimeFault();

        ModernButton rhrBtn = new() { Text = "RHRHRH (2B3G)", Size = new Size(108, 28), Variant = ButtonVariant.Secondary, Font = new Font("Segoe UI Semibold", 8.25f), Margin = new Padding(6, 2, 0, 0) };
        rhrBtn.Click += (_, _) => SendSpacecraftCommand("RHRHRH");

        ModernButton apamBtn = new() { Text = "APAM", Size = new Size(64, 28), Variant = ButtonVariant.Secondary, Font = new Font("Segoe UI Semibold", 8.25f), Margin = new Padding(6, 2, 0, 0) };
        apamBtn.Click += (_, _) => SendSpacecraftCommand("APAM");

        ModernButton sepBtn = new() { Text = "Manuel Ayrılma", Size = new Size(106, 28), Variant = ButtonVariant.Primary, Font = new Font("Segoe UI Semibold", 8.25f), Margin = new Padding(0, 2, 0, 0) };
        sepBtn.Click += (_, _) => SendSpacecraftCommand("SEP");

        cmds.Controls.Add(injectBtn);
        cmds.Controls.Add(rhrBtn);
        cmds.Controls.Add(apamBtn);
        cmds.Controls.Add(sepBtn);

        topRow.Controls.Add(termTitle);
        topRow.Controls.Add(cmds);

        commandTerminal.Dock = DockStyle.Fill;
        commandTerminal.ReadOnly = true;
        commandTerminal.BorderStyle = BorderStyle.None;
        commandTerminal.ScrollBars = RichTextBoxScrollBars.None;
        commandTerminal.BackColor = Color.FromArgb(11, 13, 20);
        commandTerminal.ForeColor = ModernTheme.TextSecondary;
        commandTerminal.Font = new Font("Consolas", 8.25f);
        commandTerminal.WordWrap = true;

        card.Controls.Add(commandTerminal);
        card.Controls.Add(topRow);
        return card;
    }

    private RoundedCard BuildSensorDetailCard()
    {
        RoundedCard card = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 10, 16, 10),
            Margin = Padding.Empty
        };

        Label title = new()
        {
            Text = "Alt Sistem Telemetrisi (17 Alan · ICD-TEL-01)",
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = ModernTheme.TextPrimary,
            Font = new Font("Segoe UI Semibold", 9.5f)
        };

        TableLayoutPanel table = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, BackColor = ModernTheme.BgCard };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));

        string[] keys = { "BMP280 Basınç", "Sıcaklık", "GPS Konum", "GPS İrtifa", "BNO055 Yönelim", "STM32 Hata Kodu", "RHRHRH / Takım" };
        for (int r = 0; r < keys.Length; r++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / keys.Length));
            Label keyLbl = new()
            {
                Text = keys[r],
                Dock = DockStyle.Fill,
                ForeColor = ModernTheme.TextSecondary,
                Font = new Font("Segoe UI", 8.5f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Label valLbl = new()
            {
                Text = "—",
                Dock = DockStyle.Fill,
                ForeColor = ModernTheme.TextPrimary,
                Font = new Font("Segoe UI Semibold", 8.75f),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };
            sensorValueLabels[keys[r]] = valLbl;
            table.Controls.Add(keyLbl, 0, r);
            table.Controls.Add(valLbl, 1, r);
        }

        card.Controls.Add(table);
        card.Controls.Add(title);
        return card;
    }

    private Panel BuildDigitalTwinScreen()
    {
        Panel screen = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgWindow };

        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = ModernTheme.BgWindow };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));

        TableLayoutPanel split = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 12) };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));

        RoundedCard twinCard = new() { Dock = DockStyle.Fill, Padding = new Padding(14), Margin = new Padding(0, 0, 12, 0) };
        Panel twinHeader = new() { Dock = DockStyle.Top, Height = 40, BackColor = ModernTheme.BgCard };
        twinHeader.Controls.Add(new Label
        {
            Text = "3B Model Uydu Dijital İkizi (Paraşüt & Ayrılma)",
            Location = new Point(0, 8),
            AutoSize = true,
            UseMnemonic = false,
            ForeColor = ModernTheme.TextPrimary,
            Font = new Font("Segoe UI Semibold", 10f)
        });

        FlowLayoutPanel twinRightBtns = new()
        {
            Dock = DockStyle.Right,
            Width = 280,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = ModernTheme.BgCard
        };

        unityToggleBtn.Text = "Harici Unity 3B";
        unityToggleBtn.Size = new Size(122, 32);
        unityToggleBtn.Variant = ButtonVariant.Secondary;
        unityToggleBtn.Margin = new Padding(8, 2, 0, 0);
        unityToggleBtn.Click += (_, _) => ToggleExternalUnity();

        ModernButton manualSepTwinBtn = new()
        {
            Text = "Manuel Ayrılma",
            Size = new Size(126, 32),
            Variant = ButtonVariant.Primary,
            Margin = new Padding(0, 2, 0, 0)
        };
        manualSepTwinBtn.Click += (_, _) => SendSpacecraftCommand("SEP");

        twinRightBtns.Controls.Add(unityToggleBtn);
        twinRightBtns.Controls.Add(manualSepTwinBtn);
        twinHeader.Controls.Add(twinRightBtns);

        Panel viewportHost = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgCard };
        builtIn3DTwin.Dock = DockStyle.Fill;
        unityHost.Dock = DockStyle.Fill;
        unityHost.Visible = false;
        viewportHost.Controls.Add(builtIn3DTwin);
        viewportHost.Controls.Add(unityHost);

        twinCard.Controls.Add(viewportHost);
        twinCard.Controls.Add(twinHeader);

        TableLayoutPanel rightCol = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        rightCol.RowStyles.Add(new RowStyle(SizeType.Percent, 74));
        rightCol.RowStyles.Add(new RowStyle(SizeType.Percent, 26));

        twinProfileChart.Dock = DockStyle.Fill;
        twinProfileChart.Margin = new Padding(0, 0, 0, 12);

        RoundedCard attitudeCard = new() { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 10), Margin = Padding.Empty };
        TableLayoutPanel attCols = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = ModernTheme.BgCard };
        for (int i = 0; i < 3; i++)
        {
            attCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        }

        attCols.Controls.Add(CreateMiniReadout("PITCH (X)", twinPitchLabel), 0, 0);
        attCols.Controls.Add(CreateMiniReadout("ROLL (Z)", twinRollLabel), 1, 0);
        attCols.Controls.Add(CreateMiniReadout("YAW (Y)", twinYawLabel), 2, 0);
        attitudeCard.Controls.Add(attCols);

        rightCol.Controls.Add(twinProfileChart, 0, 0);
        rightCol.Controls.Add(attitudeCard, 0, 1);

        split.Controls.Add(twinCard, 0, 0);
        split.Controls.Add(rightCol, 1, 0);

        RoundedCard timelineCard = new() { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 10), Margin = Padding.Empty };
        Panel timelineTop = new() { Dock = DockStyle.Top, Height = 34, BackColor = ModernTheme.BgCard };

        twinTimeLabel.Text = "Görev Zamanı: 00:00:00";
        twinTimeLabel.Dock = DockStyle.Fill;
        twinTimeLabel.UseMnemonic = false;
        twinTimeLabel.AutoEllipsis = true;
        twinTimeLabel.ForeColor = ModernTheme.TextPrimary;
        twinTimeLabel.Font = new Font("Segoe UI Semibold", 9.5f);
        twinTimeLabel.TextAlign = ContentAlignment.MiddleLeft;

        FlowLayoutPanel csvButtons = new()
        {
            Dock = DockStyle.Right,
            Width = 365,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = ModernTheme.BgCard
        };
        ModernButton openReplayBtn = new() { Text = "Kayıt Aç (3B)", Size = new Size(106, 30), Variant = ButtonVariant.Secondary, Margin = new Padding(8, 0, 0, 0) };
        openReplayBtn.Click += (_, _) => OpenSavedUnityReplay();
        ModernButton saveRawBtn = new() { Text = "Ham CSV", Size = new Size(86, 30), Variant = ButtonVariant.Secondary, Margin = new Padding(8, 0, 0, 0) };
        saveRawBtn.Click += (_, _) => SaveRawTelemetryCsv();
        ModernButton saveUnityBtn = new() { Text = "Unity CSV Kaydet", Size = new Size(134, 30), Variant = ButtonVariant.Secondary };
        saveUnityBtn.Click += (_, _) => SaveUnityReplayCsv();

        csvButtons.Controls.Add(openReplayBtn);
        csvButtons.Controls.Add(saveRawBtn);
        csvButtons.Controls.Add(saveUnityBtn);
        timelineTop.Controls.Add(twinTimeLabel);
        timelineTop.Controls.Add(csvButtons);

        timelineSlider.Dock = DockStyle.Fill;
        timelineSlider.ValueChangedByUser += (_, _) =>
        {
            playbackPosition = timelineSlider.Value;
            DisplayCurrentFrame();
        };

        timelineCard.Controls.Add(timelineSlider);
        timelineCard.Controls.Add(timelineTop);

        layout.Controls.Add(split, 0, 0);
        layout.Controls.Add(timelineCard, 0, 1);
        screen.Controls.Add(layout);
        return screen;
    }

    private Panel BuildValidationScreen()
    {
        Panel screen = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgWindow };

        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = ModernTheme.BgWindow };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 186));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        RoundedCard faultCard = new() { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 12), Margin = new Padding(0, 0, 0, 12) };

        Panel topStrip = new() { Dock = DockStyle.Top, Height = 34, BackColor = ModernTheme.BgCard };
        topStrip.Controls.Add(new Label
        {
            Text = "Hata Enjeksiyonu & ECSS Doğrulama Testi (VAL-01..VAL-11)",
            Dock = DockStyle.Left,
            Width = 480,
            UseMnemonic = false,
            ForeColor = ModernTheme.TextPrimary,
            Font = new Font("Segoe UI Semibold", 10f),
            TextAlign = ContentAlignment.MiddleLeft
        });

        FlowLayoutPanel rightTools = new() { Dock = DockStyle.Right, Width = 330, FlowDirection = FlowDirection.RightToLeft, BackColor = ModernTheme.BgCard };
        ModernButton applyFaultsBtn = new() { Text = "Hataları Uygula", Size = new Size(124, 32), Variant = ButtonVariant.Primary, Margin = new Padding(8, 0, 0, 0) };
        applyFaultsBtn.Click += (_, _) => RunCustomFaultScenario();

        anomalyFilterButton.Text = "Sadece Anomaliler";
        anomalyFilterButton.Size = new Size(140, 32);
        anomalyFilterButton.Variant = ButtonVariant.Secondary;
        anomalyFilterButton.Click += (_, _) =>
        {
            showOnlyAnomalies = !showOnlyAnomalies;
            anomalyFilterButton.IsActive = showOnlyAnomalies;
            PopulatePacketsGrid();
        };

        rightTools.Controls.Add(applyFaultsBtn);
        rightTools.Controls.Add(anomalyFilterButton);
        topStrip.Controls.Add(rightTools);

        Label purposeHint = new()
        {
            Text = "Amaç: İstediğiniz arızaları seçip 'Hataları Uygula' dediğinizde ilgili ECSS kuralı (VAL-01..11) tetiklenir, SRS gereksinimi eşleşir, ECSS skoru güncellenir ve SPR kaydı açılır.",
            Dock = DockStyle.Top,
            Height = 22,
            UseMnemonic = false,
            ForeColor = ModernTheme.TextSecondary,
            Font = new Font("Segoe UI", 8.5f),
            AutoEllipsis = true
        };

        faultSummaryLabel.Dock = DockStyle.Bottom;
        faultSummaryLabel.Height = 24;
        faultSummaryLabel.UseMnemonic = false;
        faultSummaryLabel.ForeColor = ModernTheme.AccentPrimaryHover;
        faultSummaryLabel.Font = new Font("Segoe UI Semibold", 8.75f);
        faultSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
        faultSummaryLabel.Text = "Aktif sonuç: 61 paket tarandı · 0 anomali.";

        FlowLayoutPanel pillsFlow = new()
        {
            Dock = DockStyle.Fill,
            WrapContents = true,
            Padding = new Padding(0, 6, 0, 4),
            BackColor = ModernTheme.BgCard
        };

        (MissionFaults Flag, string Label)[] options =
        {
            (MissionFaults.PacketLoss, "Paket Kaybı"),
            (MissionFaults.OutOfOrder, "Sıra Hatası"),
            (MissionFaults.HighLatency, "Gecikme >500ms"),
            (MissionFaults.CorruptedFrame, "Bozuk Paket"),
            (MissionFaults.CrcMismatch, "CRC-16 Hatası"),
            (MissionFaults.TemperatureSensorFault, "Sıcaklık Arızası"),
            (MissionFaults.PressureSensorFault, "Basınç Arızası"),
            (MissionFaults.BaroGpsAltitudeMismatch, "Baro-GPS Sapması"),
            (MissionFaults.VelocitySpike, "Hız Sıçraması"),
            (MissionFaults.BatteryCritical, "Kritik Pil"),
            (MissionFaults.OnboardErrorFlag, "STM32 Hata Kodu")
        };

        foreach ((MissionFaults flag, string label) in options)
        {
            ModernButton pill = new()
            {
                Text = label,
                Size = new Size(126, 30),
                Variant = ButtonVariant.Secondary,
                Font = new Font("Segoe UI", 8.5f),
                Margin = new Padding(0, 0, 8, 6)
            };
            pill.Click += (_, _) => pill.IsActive = !pill.IsActive;
            faultPills[flag] = pill;
            pillsFlow.Controls.Add(pill);
        }

        faultCard.Controls.Add(pillsFlow);
        faultCard.Controls.Add(faultSummaryLabel);
        faultCard.Controls.Add(purposeHint);
        faultCard.Controls.Add(topStrip);

        RoundedCard gridCard = new() { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = Padding.Empty };
        gridCard.Controls.Add(packetsGrid);

        layout.Controls.Add(faultCard, 0, 0);
        layout.Controls.Add(gridCard, 0, 1);
        screen.Controls.Add(layout);
        return screen;
    }

    private Panel BuildAssuranceScreen()
    {
        Panel screen = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgWindow };

        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = ModernTheme.BgWindow };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 146));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        RoundedCard scoreBanner = new() { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 12), Margin = new Padding(0, 0, 0, 10) };

        TableLayoutPanel bannerCols = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = ModernTheme.BgCard };
        bannerCols.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 136));
        bannerCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bannerCols.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 186));

        scoreRing.Dock = DockStyle.Fill;

        TableLayoutPanel isoStats = new() { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = ModernTheme.BgCard, Padding = new Padding(8, 18, 8, 12) };
        for (int i = 0; i < 5; i++)
        {
            isoStats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        }

        isoStats.Controls.Add(CreateIsoStat("GÜVENİLİRLİK", metricReliability), 0, 0);
        isoStats.Controls.Add(CreateIsoStat("VERİ BÜTÜNLÜĞÜ", metricIntegrity), 1, 0);
        isoStats.Controls.Add(CreateIsoStat("ZAMANLAMA", metricTimeliness), 2, 0);
        isoStats.Controls.Add(CreateIsoStat("SENSÖR TUTARLILIĞI", metricPlausibility), 3, 0);
        isoStats.Controls.Add(CreateIsoStat("RTM DOĞRULAMA", metricCoverage), 4, 0);

        Panel reportStack = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgCard, Padding = new Padding(12, 14, 0, 10) };
        ModernButton htmlBtn = new() { Text = "HTML / PDF Rapor", Dock = DockStyle.Top, Height = 38, Variant = ButtonVariant.Primary };
        htmlBtn.Click += (_, _) => SaveHtmlReport();
        Panel gap = new() { Dock = DockStyle.Top, Height = 10, BackColor = ModernTheme.BgCard };
        ModernButton jsonBtn = new() { Text = "JSON Denetim Çıktısı", Dock = DockStyle.Top, Height = 36, Variant = ButtonVariant.Secondary };
        jsonBtn.Click += (_, _) => SaveJsonReport();
        reportStack.Controls.Add(jsonBtn);
        reportStack.Controls.Add(gap);
        reportStack.Controls.Add(htmlBtn);

        bannerCols.Controls.Add(scoreRing, 0, 0);
        bannerCols.Controls.Add(isoStats, 1, 0);
        bannerCols.Controls.Add(reportStack, 2, 0);
        scoreBanner.Controls.Add(bannerCols);

        Panel subBar = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgWindow, Padding = new Padding(0, 4, 0, 4) };
        FlowLayoutPanel leftTabs = new() { Dock = DockStyle.Left, Width = 620, WrapContents = false, BackColor = ModernTheme.BgWindow };

        subTabRtm.Text = "Doğrulama & RTM (14/14)";
        subTabRtm.Size = new Size(190, 34);
        subTabRtm.Variant = ButtonVariant.Secondary;
        subTabRtm.Margin = new Padding(0, 0, 8, 0);
        subTabRtm.Click += (_, _) => SelectAssuranceSubTab(0);

        subTabRisk.Text = "Risk Matrisi (FMECA · 8)";
        subTabRisk.Size = new Size(190, 34);
        subTabRisk.Variant = ButtonVariant.Secondary;
        subTabRisk.Margin = new Padding(0, 0, 8, 0);
        subTabRisk.Click += (_, _) => SelectAssuranceSubTab(1);

        subTabSpr.Text = "SPR / Problem Kayıtları (0)";
        subTabSpr.Size = new Size(200, 34);
        subTabSpr.Variant = ButtonVariant.Secondary;
        subTabSpr.Click += (_, _) => SelectAssuranceSubTab(2);

        leftTabs.Controls.Add(subTabRtm);
        leftTabs.Controls.Add(subTabRisk);
        leftTabs.Controls.Add(subTabSpr);

        advanceSprButton.Text = "Seçili SPR Aşamasını İlerlet";
        advanceSprButton.Size = new Size(200, 34);
        advanceSprButton.Dock = DockStyle.Right;
        advanceSprButton.Variant = ButtonVariant.Primary;
        advanceSprButton.Visible = false;
        advanceSprButton.Click += (_, _) => AdvanceSelectedSprStatus();

        subBar.Controls.Add(advanceSprButton);
        subBar.Controls.Add(leftTabs);

        RoundedCard tableHost = new() { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = Padding.Empty };
        tableHost.Controls.Add(rtmGrid);
        tableHost.Controls.Add(riskGrid);
        tableHost.Controls.Add(sprGrid);

        layout.Controls.Add(scoreBanner, 0, 0);
        layout.Controls.Add(subBar, 0, 1);
        layout.Controls.Add(tableHost, 0, 2);
        screen.Controls.Add(layout);
        return screen;
    }

    private void SelectScreen(int index)
    {
        for (int i = 0; i < screens.Count; i++)
        {
            screens[i].Visible = i == index;
            navButtons[i].IsActive = i == index;
        }

        topTitleLabel.Text = ScreenTitles[index];
        UpdateAlertStrip(index);
    }

    private void SelectAssuranceSubTab(int index)
    {
        subTabRtm.IsActive = index == 0;
        subTabRisk.IsActive = index == 1;
        subTabSpr.IsActive = index == 2;
        rtmGrid.Visible = index == 0;
        riskGrid.Visible = index == 1;
        sprGrid.Visible = index == 2;
        advanceSprButton.Visible = index == 2;
    }

    private void SendSpacecraftCommand(string commandKind)
    {
        if (string.Equals(commandKind, "SEP", StringComparison.Ordinal))
        {
            _ = commandConsole.SendManualSeparation();
            if (livePort != null && livePort.IsOpen)
            {
                livePort.WriteLine($"$CMD,{SpacecraftCommandConsole.DefaultTeamId},SEP,1");
            }

            if (currentPackets.Count > 0)
            {
                int idx = Math.Clamp(timelineSlider.Value, 0, currentPackets.Count - 1);
                for (int i = idx; i < currentPackets.Count; i++)
                {
                    if (currentPackets[i].SatelliteState < SatelliteState.Separation)
                    {
                        currentPackets[i].SatelliteState = SatelliteState.Separation;
                    }
                }
            }
        }
        else if (string.Equals(commandKind, "APAM", StringComparison.Ordinal))
        {
            _ = commandConsole.SendApamCommand();
            if (livePort != null && livePort.IsOpen)
            {
                livePort.WriteLine($"$CMD,{SpacecraftCommandConsole.DefaultTeamId},APAM,1");
            }
        }
        else if (string.Equals(commandKind, "RHRHRH", StringComparison.Ordinal))
        {
            _ = commandConsole.SendRhrhrhCode("2B3G");
            if (livePort != null && livePort.IsOpen)
            {
                livePort.WriteLine($"$CMD,{SpacecraftCommandConsole.DefaultTeamId},RHRHRH,2B3G");
            }

            if (currentPackets.Count > 0)
            {
                int idx = Math.Clamp(timelineSlider.Value, 0, currentPackets.Count - 1);
                for (int i = idx; i < currentPackets.Count; i++)
                {
                    currentPackets[i].RhrhrhCode = commandConsole.ActiveRhrhrhCode;
                }
            }
        }

        RefreshCommandTerminal();
        DisplayCurrentFrame();
    }

    private void InjectLiveRuntimeFault()
    {
        if (currentPackets.Count == 0)
        {
            return;
        }

        int idx = Math.Clamp(timelineSlider.Value, 0, currentPackets.Count - 1);
        TelemetryPacket target = currentPackets[idx];
        target.ProvidedCrcHex = "DEAD";
        target.HasCrc = true;
        target.CrcValid = false;
        target.BatteryVoltageV = 5.42;
        target.ErrorCode = "0010";

        commandConsole.LogSystemEvent(
            string.Create(CultureInfo.InvariantCulture, $"INJECT@#{target.PacketNumber}"),
            "KRİTİK",
            "Canlı CRC-16 + Kritik Pil (<6.0V) arızası enjekte edildi");

        customBannerMessage = null;
        RefreshCommandTerminal();
        ApplyMissionData(idx);
    }

    private void RefreshCommandTerminal()
    {
        StringBuilder sb = new();
        foreach (CommandAuditEntry entry in commandConsole.AuditLog.TakeLast(8))
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"[{entry.TimestampUtc.ToLocalTime():HH:mm:ss}] {entry.Direction,-10} | {entry.WireFrame,-24} | {entry.Status,-10} | {entry.Description}"));
        }

        if (currentPackets.Count > 0)
        {
            int idx = Math.Clamp(timelineSlider.Value, 0, currentPackets.Count - 1);
            TelemetryPacket p = currentPackets[idx];
            string raw = string.IsNullOrWhiteSpace(p.RawLine) ? TelemetryPacketParser.Serialize(p, includeCrc: true) : p.RawLine;
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"[TELEMETRİ ] RAW #{p.PacketNumber:00}     | {raw}"));
        }

        commandTerminal.Text = sb.ToString();
        commandTerminal.SelectionStart = commandTerminal.TextLength;
        commandTerminal.ScrollToCaret();
    }

    private void LoadPresetMission(MissionScenarioPreset preset, bool autoPlay)
    {
        DisconnectSerial();
        playbackTimer.Stop();
        UpdatePlayButtonText();
        commandConsole.ResetState();

        suppressScenarioEvent = true;
        scenarioPicker.SelectedIndex = Array.IndexOf(Presets, preset);
        suppressScenarioEvent = false;

        customBannerMessage = null;
        currentScenarioName = MissionSimulator.GetScenarioDisplayName(preset);
        currentPackets = MissionSimulator.Simulate(preset).ToList();

        int previewIdx = autoPlay ? 0 : Math.Max(0, currentPackets.Count - 1);
        ApplyMissionData(previewIdx);

        if (autoPlay)
        {
            StartSimulationPlayback();
        }
    }

    private void RunCustomFaultScenario()
    {
        DisconnectSerial();
        playbackTimer.Stop();
        UpdatePlayButtonText();
        commandConsole.ResetState();

        MissionFaults selected = MissionFaults.None;
        foreach ((MissionFaults flag, ModernButton pill) in faultPills)
        {
            if (pill.IsActive)
            {
                selected |= flag;
            }
        }

        suppressScenarioEvent = true;
        scenarioPicker.SelectedIndex = Presets.Length;
        suppressScenarioEvent = false;

        FaultInjectionConfig config = new() { ActiveFaults = selected };
        customBannerMessage = null;
        currentScenarioName = selected == MissionFaults.None ? "Özel Senaryo (Normal)" : "Özel Çoklu Hata Enjeksiyonu";
        currentPackets = MissionSimulator.Simulate(config).ToList();

        showOnlyAnomalies = selected != MissionFaults.None;
        anomalyFilterButton.IsActive = showOnlyAnomalies;

        ApplyMissionData(Math.Max(0, currentPackets.Count - 1));
    }

    private void ApplyMissionData(int frameIndex)
    {
        currentSummary = TelemetryValidator.ValidateMission(currentPackets, currentScenarioName);
        currentSprs = RiskAndSprManager.GenerateSprsFromValidation(currentSummary);
        currentMetrics = MissionScoreCalculator.Calculate(currentSummary, currentRtm);

        UpdateScoreDisplays();
        UpdateFaultSummary();
        PopulatePacketsGrid();
        PopulateSprGrid();

        subTabSpr.Text = string.Create(CultureInfo.InvariantCulture, $"SPR / Problem Kayıtları ({currentSprs.Count})");
        timelineSlider.Maximum = Math.Max(0, currentPackets.Count - 1);
        timelineSlider.Value = Math.Clamp(frameIndex, 0, timelineSlider.Maximum);
        playbackPosition = timelineSlider.Value;

        int activeScreen = screens.FindIndex(s => s.Visible);
        UpdateAlertStrip(activeScreen >= 0 ? activeScreen : 0);
        DisplayCurrentFrame();
    }

    private void UpdateFaultSummary()
    {
        string[] triggeredRules = currentSummary.PacketResults
            .SelectMany(r => r.Issues)
            .Select(i => i.RuleId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (triggeredRules.Length == 0)
        {
            faultSummaryLabel.ForeColor = ModernTheme.StatusOk;
            faultSummaryLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"✓ Sonuç: {currentSummary.TotalPackets} paket tarandı · 0 anomali · 0 SPR · ECSS Skor: {currentMetrics.OverallAssuranceScore:F1}/100 ({currentMetrics.Grade})");
        }
        else
        {
            faultSummaryLabel.ForeColor = ModernTheme.AccentCoral;
            faultSummaryLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"⚠ Sonuç: {currentSummary.TotalPackets} paket tarandı · {currentSummary.AnomalousPackets} anomalili paket ({string.Join(", ", triggeredRules)}) · {currentSprs.Count} SPR açıldı · Skor: {currentMetrics.OverallAssuranceScore:F1}/100 ({currentMetrics.Grade})");
        }
    }

    private void UpdateAlertStrip(int activeScreenIndex)
    {
        if (activeScreenIndex == 4)
        {
            alertStrip.Visible = false;
            return;
        }

        if (!string.IsNullOrEmpty(customBannerMessage))
        {
            alertStrip.Visible = true;
            alertStrip.FillColor = customBannerIsInfo ? Color.FromArgb(20, 32, 54) : Color.FromArgb(46, 20, 28);
            alertStrip.BorderColor = customBannerIsInfo ? ModernTheme.AccentPrimary : ModernTheme.AccentCoral;
            alertLabel.Text = customBannerMessage;
            alertActionButton.Visible = currentSummary.AnomalousPackets > 0 && activeScreenIndex != 2;
            return;
        }

        if (currentSummary.AnomalousPackets > 0 && activeScreenIndex != 2)
        {
            string[] rules = currentSummary.PacketResults
                .SelectMany(r => r.Issues)
                .Select(i => i.RuleId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            alertStrip.Visible = true;
            alertStrip.FillColor = Color.FromArgb(44, 18, 26);
            alertStrip.BorderColor = ModernTheme.AccentCoral;
            alertLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"⚠ {currentSummary.AnomalousPackets} Anomalili Paket Yakalandı ({string.Join(", ", rules)})  ·  {currentSprs.Count} SPR Açıldı  ·  ECSS Skor: {currentMetrics.OverallAssuranceScore:F1}/100 — {currentMetrics.Grade}");
            alertActionButton.Visible = true;
            return;
        }

        alertStrip.Visible = false;
    }

    private void UpdateScoreDisplays()
    {
        Color scoreColor = currentMetrics.OverallAssuranceScore >= 85.0
            ? ModernTheme.AccentPrimaryHover
            : (currentMetrics.OverallAssuranceScore >= 70.0 ? ModernTheme.AccentAmber : ModernTheme.AccentCoral);

        sidebarScoreValue.Text = string.Create(CultureInfo.InvariantCulture, $"{currentMetrics.OverallAssuranceScore:F1} / 100");
        sidebarScoreValue.ForeColor = scoreColor;
        sidebarScoreGrade.Text = currentMetrics.Grade;
        sidebarScoreGrade.ForeColor = scoreColor;

        scoreRing.SetScore(currentMetrics.OverallAssuranceScore, currentMetrics.Grade);
        metricReliability.Text = string.Create(CultureInfo.InvariantCulture, $"%{currentMetrics.ReliabilityScore:F1}");
        metricIntegrity.Text = string.Create(CultureInfo.InvariantCulture, $"%{currentMetrics.IntegrityScore:F1}");
        metricTimeliness.Text = string.Create(CultureInfo.InvariantCulture, $"%{currentMetrics.TimelinessScore:F1}");
        metricPlausibility.Text = string.Create(CultureInfo.InvariantCulture, $"%{currentMetrics.SensorPlausibilityScore:F1}");
        metricCoverage.Text = string.Create(CultureInfo.InvariantCulture, $"%{currentMetrics.VerificationCoveragePercent:F0}");
    }

    private void PopulatePacketsGrid()
    {
        packetsGrid.Rows.Clear();
        for (int i = 0; i < currentPackets.Count; i++)
        {
            PacketValidationResult r = currentSummary.PacketResults[i];
            if (showOnlyAnomalies && r.IsNormal)
            {
                continue;
            }

            TelemetryPacket p = currentPackets[i];
            string crcText = !p.HasCrc ? "Yok" : (p.CrcValid ? $"OK · {p.ProvidedCrcHex}" : $"HATA · {p.ProvidedCrcHex}");
            string ruleText = r.IsNormal ? "—" : string.Join(", ", r.Issues.Select(x => x.RuleId).Distinct(StringComparer.Ordinal));
            string reqText = r.IsNormal ? "—" : string.Join(", ", r.Issues.Select(x => x.RequirementId).Distinct(StringComparer.Ordinal));
            string sevText = r.IsNormal ? "Normal" : r.MaxSeverity.ToString();

            int rowIdx = packetsGrid.Rows.Add(
                string.Create(CultureInfo.InvariantCulture, $"#{p.PacketNumber}"),
                string.Create(CultureInfo.InvariantCulture, $"{p.TimeSeconds} sn"),
                ruleText,
                reqText,
                sevText,
                crcText,
                r.SummaryText);

            DataGridViewRow row = packetsGrid.Rows[rowIdx];
            row.Cells[4].Style.ForeColor = r.IsNormal
                ? ModernTheme.StatusOk
                : (r.MaxSeverity >= AnomalySeverity.Major ? ModernTheme.AccentCoral : ModernTheme.AccentAmber);
            row.Cells[5].Style.ForeColor = !p.HasCrc ? ModernTheme.TextMuted : (p.CrcValid ? ModernTheme.StatusOk : ModernTheme.AccentCoral);
            row.Cells[6].Style.ForeColor = r.IsNormal
                ? ModernTheme.StatusOk
                : (r.MaxSeverity >= AnomalySeverity.Major ? ModernTheme.AccentCoral : ModernTheme.AccentAmber);
        }
    }

    private void PopulateRiskGrid()
    {
        riskGrid.Rows.Clear();
        foreach (RiskItem risk in currentRisks)
        {
            int idx = riskGrid.Rows.Add(
                risk.RiskId,
                risk.Subsystem,
                risk.HazardDescription,
                risk.Criticality.ToString(),
                string.Create(CultureInfo.InvariantCulture, $"{risk.RiskScore} ({risk.RiskLevel})"),
                risk.MitigationStrategy);

            riskGrid.Rows[idx].Cells[4].Style.ForeColor = risk.RiskScore >= 12
                ? ModernTheme.AccentCoral
                : (risk.RiskScore >= 6 ? ModernTheme.AccentAmber : ModernTheme.StatusOk);
        }
    }

    private void PopulateSprGrid()
    {
        sprGrid.Rows.Clear();
        foreach (SoftwareProblemReport spr in currentSprs)
        {
            int idx = sprGrid.Rows.Add(
                spr.SprId,
                spr.RuleId,
                spr.RequirementId,
                spr.Severity.ToString(),
                spr.Description,
                spr.CorrectiveAction,
                RiskAndSprManager.GetStatusLabel(spr.Status));

            sprGrid.Rows[idx].Cells[3].Style.ForeColor = spr.Severity >= AnomalySeverity.Major
                ? ModernTheme.AccentCoral
                : ModernTheme.AccentAmber;
            sprGrid.Rows[idx].Cells[6].Style.ForeColor = spr.Status == SprStatus.VerifiedClosed
                ? ModernTheme.StatusOk
                : ModernTheme.AccentPrimaryHover;
        }
    }

    private void AdvanceSelectedSprStatus()
    {
        if (sprGrid.SelectedRows.Count == 0)
        {
            return;
        }

        int idx = sprGrid.SelectedRows[0].Index;
        if (idx >= 0 && idx < currentSprs.Count && RiskAndSprManager.AdvanceStatus(currentSprs[idx]))
        {
            PopulateSprGrid();
            if (idx < sprGrid.Rows.Count)
            {
                sprGrid.Rows[idx].Selected = true;
            }
        }
    }

    private void RunVerificationSuite()
    {
        currentRtm = VerificationEngine.RunVerificationSuite();
        rtmGrid.Rows.Clear();
        int passed = 0;

        foreach (TraceabilityRecord rec in currentRtm)
        {
            if (rec.Passed)
            {
                passed++;
            }

            int idx = rtmGrid.Rows.Add(
                rec.RequirementId,
                rec.RequirementTitle,
                rec.StandardReference,
                rec.TestCaseId,
                rec.ObservedResult,
                rec.Passed ? "● GEÇTİ" : "● BAŞARISIZ");

            rtmGrid.Rows[idx].Cells[5].Style.ForeColor = rec.Passed ? ModernTheme.StatusOk : ModernTheme.AccentCoral;
        }

        subTabRtm.Text = string.Create(CultureInfo.InvariantCulture, $"Doğrulama & RTM ({passed}/{currentRtm.Count})");
        if (currentPackets.Count > 0)
        {
            currentMetrics = MissionScoreCalculator.Calculate(currentSummary, currentRtm);
            UpdateScoreDisplays();
        }
    }

    private void DisplayCurrentFrame()
    {
        if (currentPackets.Count == 0)
        {
            unityHost.ClearFrame();
            topSubtitleLabel.Text = $"{currentScenarioName} · Veri bekleniyor";
            return;
        }

        int idx = Math.Clamp(timelineSlider.Value, 0, currentPackets.Count - 1);
        TelemetryPacket frame = currentPackets[idx];
        PacketValidationResult validation = currentSummary.PacketResults[idx];

        phaseStepper.SetPhase(frame.SatelliteState, !validation.IsNormal || currentSummary.AnomalousPackets > 0);
        topSubtitleLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{currentScenarioName}  ·  Faz: {frame.SatelliteState}  ·  Paket #{frame.PacketNumber} ({idx + 1}/{currentPackets.Count})  ·  Anomali: {currentSummary.AnomalousPackets}");

        if (frame.IsStructurallyValid)
        {
            // Smooth sub-frame interpolation for silky 25 FPS PFD & 3D Digital Twin motion
            double drawPitch = frame.PitchDeg;
            double drawRoll = frame.RollDeg;
            double drawYaw = frame.YawDeg;
            double drawAlt = frame.AltitudeM;
            int nextIdx = Math.Min(idx + 1, currentPackets.Count - 1);
            double frac = Math.Clamp(playbackPosition - idx, 0.0, 1.0);
            if (nextIdx > idx && frac > 0.001 && currentPackets[nextIdx].IsStructurallyValid)
            {
                TelemetryPacket next = currentPackets[nextIdx];
                drawPitch = frame.PitchDeg + ((next.PitchDeg - frame.PitchDeg) * frac);
                drawRoll = frame.RollDeg + ((next.RollDeg - frame.RollDeg) * frac);
                double dyaw = ((next.YawDeg - frame.YawDeg + 540.0) % 360.0) - 180.0;
                drawYaw = (frame.YawDeg + (dyaw * frac) + 360.0) % 360.0;
                drawAlt = frame.AltitudeM + ((next.AltitudeM - frame.AltitudeM) * frac);
            }

            double phaseProg = ComputePhaseProgress(idx, frame.SatelliteState, frac);
            pfdHorizon.UpdateAttitude(drawPitch, drawRoll, drawYaw);
            builtIn3DTwin.UpdateTelemetry(
                drawPitch,
                drawRoll,
                drawYaw,
                drawAlt,
                Math.Max(100.0, currentSummary.MaxAltitudeM),
                frame.SatelliteState,
                phaseProg,
                !validation.IsNormal,
                validation.SummaryText);

            if (usingExternalUnity)
            {
                unityHost.ShowFrame(frame.ReplayTimeSeconds + frac, drawAlt, drawPitch, drawRoll, drawYaw);
            }

            kpiAltitudeMain.Text = string.Create(CultureInfo.InvariantCulture, $"{frame.AltitudeM:F1} m");
            kpiAltitudeSub.Text = string.Create(CultureInfo.InvariantCulture, $"GPS İrtifa: {frame.GpsAltitudeM:F1} m");

            kpiSpeedMain.Text = string.Create(CultureInfo.InvariantCulture, $"{frame.VerticalSpeedMs:+0.0;-0.0;0.0} m/s");
            kpiSpeedSub.Text = $"Uçuş Fazı: {frame.SatelliteState}";

            kpiPowerMain.Text = string.Create(CultureInfo.InvariantCulture, $"{frame.BatteryVoltageV:F2} V");
            kpiPowerMain.ForeColor = frame.BatteryVoltageV < TelemetryValidator.BatteryCriticalV
                ? ModernTheme.AccentCoral
                : ModernTheme.TextPrimary;
            kpiPowerSub.Text = string.Create(CultureInfo.InvariantCulture, $"{frame.TemperatureC:F1} °C  ·  {frame.PressurePa / 100.0:F0} hPa");

            sensorValueLabels["BMP280 Basınç"].Text = string.Create(CultureInfo.InvariantCulture, $"{frame.PressurePa:F0} Pa ({frame.PressurePa / 100.0:F1} hPa)");
            sensorValueLabels["Sıcaklık"].Text = string.Create(CultureInfo.InvariantCulture, $"{frame.TemperatureC:F2} °C");
            sensorValueLabels["GPS Konum"].Text = string.Create(CultureInfo.InvariantCulture, $"{frame.GpsLatitude:F5}, {frame.GpsLongitude:F5}");
            sensorValueLabels["GPS İrtifa"].Text = string.Create(CultureInfo.InvariantCulture, $"{frame.GpsAltitudeM:F1} m");
            sensorValueLabels["BNO055 Yönelim"].Text = string.Create(CultureInfo.InvariantCulture, $"P {frame.PitchDeg:F1}°  R {frame.RollDeg:F1}°  Y {frame.YawDeg:F0}°");
            sensorValueLabels["STM32 Hata Kodu"].Text = frame.ErrorCode;
            sensorValueLabels["RHRHRH / Takım"].Text = string.Create(CultureInfo.InvariantCulture, $"{frame.RhrhrhCode} · #{frame.TeamId}");

            twinPitchLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{frame.PitchDeg:F1}°");
            twinRollLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{frame.RollDeg:F1}°");
            twinYawLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{frame.YawDeg:F1}°");
        }
        else
        {
            builtIn3DTwin.UpdateTelemetry(0, 0, 0, 0, Math.Max(100.0, currentSummary.MaxAltitudeM), frame.SatelliteState, 0.0, true, "Bozuk paket");
            kpiAltitudeMain.Text = kpiSpeedMain.Text = kpiPowerMain.Text = "BOZUK";
            kpiAltitudeSub.Text = kpiSpeedSub.Text = kpiPowerSub.Text = "Çerçeve ayrıştırılamadı";
        }

        if (currentSummary.AnomalousPackets == 0)
        {
            kpiStatusMain.Text = "Normal";
            kpiStatusMain.ForeColor = ModernTheme.StatusOk;
            kpiStatusSub.Text = frame.HasCrc ? $"CRC-16 OK ({frame.ProvidedCrcHex})" : "17-alan standart akış";
        }
        else
        {
            kpiStatusMain.Text = string.Create(CultureInfo.InvariantCulture, $"{currentSummary.AnomalousPackets} Anomali");
            kpiStatusMain.ForeColor = ModernTheme.AccentCoral;
            kpiStatusSub.Text = validation.IsNormal
                ? string.Create(CultureInfo.InvariantCulture, $"Toplam {currentSummary.TotalIssues} bulgu · Bu kare temiz")
                : validation.SummaryText;
        }

        twinTimeLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Görev Zamanı: {frame.MissionClock}   ·   İrtifa: {frame.AltitudeM:F1} m   ·   Faz: {frame.SatelliteState}");

        // Update GPS Radar track
        List<(double Lat, double Lon, bool HasAnomaly)> gpsTrack = new(currentPackets.Count);
        int radarActiveIdx = 0;
        for (int i = 0; i < currentPackets.Count; i++)
        {
            if (currentPackets[i].IsStructurallyValid)
            {
                if (i <= idx)
                {
                    radarActiveIdx = gpsTrack.Count;
                }

                gpsTrack.Add((currentPackets[i].GpsLatitude, currentPackets[i].GpsLongitude, !currentSummary.PacketResults[i].IsNormal));
            }
        }

        gpsRadar.SetTrack(gpsTrack, radarActiveIdx);

        TelemetryPacket[] upToNow = currentPackets.Take(idx + 1).Where(p => p.IsStructurallyValid).ToArray();
        TelemetryPacket[] allValid = currentPackets.Where(p => p.IsStructurallyValid).ToArray();
        double[] anomalyTimes = currentSummary.PacketResults
            .Where(r => !r.IsNormal)
            .Select(r => (double)r.TimeSeconds)
            .ToArray();

        (double X, double Y)? cursor = frame.IsStructurallyValid ? (frame.TimeSeconds, frame.AltitudeM) : null;

        mainAltitudeChart.SetData(
            "Uçuş İrtifa Profili",
            "BMP280 Barometrik İrtifa ve GPS Çapraz Doğrulaması",
            " m",
            new[]
            {
                new ChartSeriesData("Barometrik İrtifa", ModernTheme.AccentPrimary, false, upToNow.Select(p => ((double)p.TimeSeconds, p.AltitudeM)).ToArray(), FillArea: true),
                new ChartSeriesData("GPS İrtifa", ModernTheme.AccentIndigo, true, upToNow.Select(p => ((double)p.TimeSeconds, p.GpsAltitudeM)).ToArray())
            },
            anomalyTimes,
            cursor);

        twinProfileChart.SetData(
            "2B Uçuş Yörüngesi",
            "Seçili zaman karesi ve tespit edilen anomaliler",
            " m",
            new[]
            {
                new ChartSeriesData("Yörünge", ModernTheme.AccentPrimary, false, allValid.Select(p => ((double)p.TimeSeconds, p.AltitudeM)).ToArray(), FillArea: true)
            },
            anomalyTimes,
            cursor);

        RefreshCommandTerminal();
    }

    private double ComputePhaseProgress(int currentIdx, SatelliteState state, double subFrameFrac)
    {
        int start = currentIdx;
        while (start > 0 && currentPackets[start - 1].SatelliteState == state)
        {
            start--;
        }

        int end = currentIdx;
        while (end + 1 < currentPackets.Count && currentPackets[end + 1].SatelliteState == state)
        {
            end++;
        }

        double span = Math.Max(1.0, (end - start) + 1.0);
        return Math.Clamp(((currentIdx - start) + subFrameFrac) / span, 0.0, 1.0);
    }

    private void OnPlaybackTick()
    {
        if (currentPackets.Count == 0)
        {
            playbackTimer.Stop();
            UpdatePlayButtonText();
            return;
        }

        double speed = SpeedOptions[speedOptionIndex];
        double dtSeconds = playbackTimer.Interval / 1000.0;
        playbackPosition = Math.Min(timelineSlider.Maximum, playbackPosition + (dtSeconds * speed));
        int discreteIdx = Math.Clamp((int)Math.Floor(playbackPosition), 0, timelineSlider.Maximum);
        timelineSlider.Value = discreteIdx;
        DisplayCurrentFrame();

        if (playbackPosition >= timelineSlider.Maximum)
        {
            playbackTimer.Stop();
            UpdatePlayButtonText();
        }
    }

    private void CyclePlaybackSpeed()
    {
        speedOptionIndex = (speedOptionIndex + 1) % SpeedOptions.Length;
        double speed = SpeedOptions[speedOptionIndex];
        speedButton.Text = string.Create(CultureInfo.InvariantCulture, $"Hız: {speed:0.#}x");
    }

    private void StartSimulationPlayback()
    {
        if (currentPackets.Count == 0)
        {
            return;
        }

        if (timelineSlider.Value >= timelineSlider.Maximum)
        {
            playbackPosition = 0.0;
            timelineSlider.Value = 0;
            DisplayCurrentFrame();
        }
        else
        {
            playbackPosition = timelineSlider.Value;
        }

        playbackTimer.Start();
        UpdatePlayButtonText();
    }

    private void TogglePlayback()
    {
        if (livePort != null || currentPackets.Count == 0)
        {
            return;
        }

        if (playbackTimer.Enabled)
        {
            playbackTimer.Stop();
            UpdatePlayButtonText();
            return;
        }

        StartSimulationPlayback();
    }

    private void UpdatePlayButtonText()
    {
        playPauseButton.Text = playbackTimer.Enabled ? "❚❚  Duraklat" : "▶  Başlat";
    }

    private void ToggleExternalUnity()
    {
        if (usingExternalUnity)
        {
            unityHost.StopPlayer();
            unityHost.Visible = false;
            builtIn3DTwin.Visible = true;
            usingExternalUnity = false;
            unityToggleBtn.Text = "Harici Unity 3B";
            unityToggleBtn.IsActive = false;
            return;
        }

        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        string? unityExe = null;
        for (int d = 0; d < 6 && dir != null; d++)
        {
            string candidate = Path.Combine(dir.FullName, "Unity3D", "LunaTwin.exe");
            if (File.Exists(candidate))
            {
                unityExe = candidate;
                break;
            }

            dir = dir.Parent;
        }

        if (unityExe == null)
        {
            MessageBox.Show(
                this,
                "Harici Unity oynatıcısı (Unity3D\\LunaTwin.exe) henüz derlenmemiş.\n\n" +
                "Dahili gerçek zamanlı 3B Dijital İkiz motoru (paraşüt + ayrılma + 360° kamera) aktif olarak çalışmaya devam ediyor.\n\n" +
                "İsterseniz ileride UnityProject/Assets/Scenes/Scene3D.unity sahnesini Unity3D\\LunaTwin.exe olarak derleyip harici Unity görünümüne geçebilirsiniz.",
                "3B Dijital İkiz",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        builtIn3DTwin.Visible = false;
        unityHost.Visible = true;
        usingExternalUnity = true;
        unityToggleBtn.Text = "Dahili 3B'ye Dön";
        unityToggleBtn.IsActive = true;
        unityHost.StartLive();
        DisplayCurrentFrame();
    }

    private void OpenComDialog()
    {
        if (livePort != null)
        {
            DialogResult disconnect = MessageBox.Show(
                this,
                $"{livePort.PortName} bağlantısı açık. Bağlantı kesilsin mi?",
                Text,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (disconnect == DialogResult.Yes)
            {
                DisconnectSerial();
            }

            return;
        }

        using SerialConnectionDialog dialog = new(null);
        if (dialog.ShowDialog(this) == DialogResult.OK && dialog.SelectedPort != null)
        {
            ConnectSerial(dialog.SelectedPort, dialog.SelectedBaud);
        }
    }

    private void ConnectSerial(string portName, int baud)
    {
        SerialPort port = new(portName, baud, Parity.None, 8, StopBits.One);
        try
        {
            port.Open();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            port.Dispose();
            MessageBox.Show(this, $"{portName} açılamadı: {ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        livePort = port;
        playbackTimer.Stop();
        UpdatePlayButtonText();
        liveRecording.Clear();
        liveReceived = 0;
        liveInvalid = 0;
        pendingLine.Clear();
        oversizedLine = false;
        currentScenarioName = $"Canlı COM ({portName})";
        currentPackets = new List<TelemetryPacket>();
        comButton.Text = $"{portName} Bağlı";
        comButton.StatusDotColor = ModernTheme.StatusOk;
        commandConsole.LogSystemEvent(portName, "BAĞLANDI", $"STM32 seri port açıldı ({baud} 8N1)");
        serialClock.Restart();
        serialTimer.Start();
        DisplayCurrentFrame();
    }

    private void DisconnectSerial()
    {
        serialTimer.Stop();
        serialClock.Stop();
        SerialPort? active = livePort;
        livePort = null;
        if (active != null)
        {
            try
            {
                active.Dispose();
            }
            catch (IOException)
            {
                // Ignore unplugged USB adapter.
            }
        }

        comButton.Text = "COM / Donanım";
        comButton.StatusDotColor = ModernTheme.TextMuted;
    }

    private void ReadSerialData()
    {
        if (livePort == null)
        {
            return;
        }

        string chunk;
        try
        {
            chunk = livePort.ReadExisting();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            DisconnectSerial();
            return;
        }

        bool updated = false;
        int elapsedSeconds = (int)serialClock.Elapsed.TotalSeconds;

        foreach (char ch in chunk)
        {
            if (ch == '\n')
            {
                string line = pendingLine.ToString().Trim();
                if (TelemetryPacketParser.IsControlAckLine(line))
                {
                    commandConsole.LogSystemEvent(line, "ACK", "STM32 donanım onayı alındı");
                    updated = true;
                }
                else if (oversizedLine || !string.IsNullOrEmpty(line))
                {
                    liveReceived++;
                    if (oversizedLine || !TelemetryPacketParser.TryParse(line, elapsedSeconds, serialClock.Elapsed.TotalSeconds, 80, out TelemetryPacket parsed))
                    {
                        liveInvalid++;
                        liveRecording.Add(new TelemetryPacket
                        {
                            PacketNumber = liveReceived,
                            TimeSeconds = elapsedSeconds,
                            ReplayTimeSeconds = serialClock.Elapsed.TotalSeconds,
                            IsStructurallyValid = false,
                            RawLine = line
                        });
                    }
                    else
                    {
                        liveRecording.Add(parsed);
                    }

                    updated = true;
                }

                pendingLine.Clear();
                oversizedLine = false;
            }
            else if (pendingLine.Length < TelemetryPacketParser.MaxLineLength)
            {
                pendingLine.Append(ch);
            }
            else
            {
                oversizedLine = true;
            }
        }

        if (updated)
        {
            currentPackets = liveRecording.Skip(Math.Max(0, liveRecording.Count - 200)).ToList();
            ApplyMissionData(currentPackets.Count - 1);
        }
    }

    private void OpenSilCsvFile()
    {
        using OpenFileDialog dialog = new()
        {
            Filter = "STM32 SIL / Telemetri CSV (*.csv;*.txt)|*.csv;*.txt",
            Title = "STM32 SIL Telemetri Kaydı Seç"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            DisconnectSerial();
            playbackTimer.Stop();
            UpdatePlayButtonText();
            string[] lines = File.ReadAllLines(dialog.FileName);
            IReadOnlyList<TelemetryPacket> loaded = ReplayCsvService.LoadRawTelemetryLines(lines);
            if (loaded.Count == 0)
            {
                MessageBox.Show(this, "Dosyada geçerli 17/18 alanlı Luna telemetri satırı bulunamadı.", Text);
                return;
            }

            suppressScenarioEvent = true;
            scenarioPicker.SelectedIndex = Presets.Length;
            suppressScenarioEvent = false;

            string fileName = Path.GetFileName(dialog.FileName);
            currentScenarioName = $"SIL Kaydı: {fileName}";
            currentPackets = loaded.ToList();

            MissionValidationSummary previewSum = TelemetryValidator.ValidateMission(loaded, currentScenarioName);
            MissionQualityMetrics previewMetrics = MissionScoreCalculator.Calculate(previewSum, currentRtm);
            customBannerIsInfo = previewSum.AnomalousPackets == 0;
            customBannerMessage = string.Create(
                CultureInfo.InvariantCulture,
                $"✓ STM32 SIL Dosyası Yüklendi: {fileName}  ·  {previewSum.TotalPackets} Paket  ·  Azami {previewSum.MaxAltitudeM:F0} m  ·  {previewSum.AnomalousPackets} Anomali  ·  ECSS Skor: {previewMetrics.OverallAssuranceScore:F1}/100 ({previewMetrics.Grade})");

            commandConsole.LogSystemEvent(fileName, "SIL YÜKLENDİ", $"{previewSum.TotalPackets} paket, {previewSum.AnomalousPackets} anomali doğrulandı");
            SelectScreen(0);
            ApplyMissionData(Math.Max(0, loaded.Count - 1));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "SIL CSV okunamadı", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SaveUnityReplayCsv()
    {
        if (currentPackets.Count == 0)
        {
            return;
        }

        using SaveFileDialog dialog = new() { Filter = "Unity Replay CSV (*.csv)|*.csv", FileName = "luna-unity-replay.csv" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        ReplayCsvService.WriteUnityReplayFile(dialog.FileName, currentPackets);
        MessageBox.Show(this, "Unity 3B oynatma kaydı kaydedildi.", Text);
    }

    private void SaveRawTelemetryCsv()
    {
        if (currentPackets.Count == 0)
        {
            return;
        }

        using SaveFileDialog dialog = new() { Filter = "Ham Telemetri CSV (*.csv)|*.csv", FileName = "luna-telemetri-18alan.csv" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        File.WriteAllText(dialog.FileName, ReplayCsvService.BuildRawTelemetryCsv(currentPackets, includeCrc: true), Encoding.UTF8);
        MessageBox.Show(this, "17+CRC ham telemetri kaydı kaydedildi.", Text);
    }

    private void OpenSavedUnityReplay()
    {
        using OpenFileDialog dialog = new() { Filter = "Luna Unity Replay (*.csv)|*.csv" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        using StreamReader reader = new(dialog.FileName);
        if (!ReplayCsvService.IsValidUnityReplayHeader(reader.ReadLine()))
        {
            MessageBox.Show(this, "Lütfen 'Unity CSV Kaydet' ile oluşturulan bir dosya seçin.", Text);
            return;
        }

        playbackTimer.Stop();
        UpdatePlayButtonText();
        SelectScreen(1);
        if (usingExternalUnity)
        {
            unityHost.PlaySaved(dialog.FileName);
        }
        else
        {
            MessageBox.Show(this, "Unity Replay CSV doğrulandı. Dahili 3B oynatma için zaman çubuğunu kullanabilir veya 'SIL CSV Yükle' ile ham kaydı açabilirsiniz.", Text);
        }
    }

    private void SaveHtmlReport()
    {
        if (currentPackets.Count == 0)
        {
            return;
        }

        RunVerificationSuite();
        using SaveFileDialog dialog = new()
        {
            Filter = "HTML Doğrulama Raporu (*.html)|*.html",
            FileName = "luna-ecss-dogrulama-raporu.html"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        string html = HtmlReportGenerator.Generate(
            currentPackets,
            currentSummary,
            currentRtm,
            currentRisks,
            currentSprs,
            currentMetrics);
        File.WriteAllText(dialog.FileName, html, Encoding.UTF8);

        DialogResult openNow = MessageBox.Show(
            this,
            "HTML doğrulama raporu kaydedildi (tarayıcıda Ctrl+P ile PDF olarak kaydedebilirsiniz).\nŞimdi tarayıcıda açılsın mı?",
            Text,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information);

        if (openNow == DialogResult.Yes)
        {
            Process.Start(new ProcessStartInfo { FileName = dialog.FileName, UseShellExecute = true });
        }
    }

    private void SaveJsonReport()
    {
        if (currentPackets.Count == 0)
        {
            return;
        }

        RunVerificationSuite();
        using SaveFileDialog dialog = new()
        {
            Filter = "JSON Denetim Raporu (*.json)|*.json",
            FileName = "luna-ecss-audit.json"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        string json = JsonReportExporter.Serialize(currentSummary, currentRtm, currentRisks, currentSprs, currentMetrics);
        File.WriteAllText(dialog.FileName, json, Encoding.UTF8);
        MessageBox.Show(this, "JSON denetim raporu kaydedildi.", Text);
    }

    private static RoundedCard CreateKpiCard(string caption, Label mainLabel, Label subLabel, Color accent, Padding margin)
    {
        RoundedCard card = new()
        {
            Dock = DockStyle.Fill,
            AccentTopColor = accent,
            Padding = new Padding(14, 10, 12, 8),
            Margin = margin
        };

        Label title = new()
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 18,
            UseMnemonic = false,
            ForeColor = ModernTheme.TextMuted,
            Font = new Font("Segoe UI Semibold", 7.75f)
        };

        mainLabel.Dock = DockStyle.Top;
        mainLabel.Height = 32;
        mainLabel.UseMnemonic = false;
        mainLabel.ForeColor = ModernTheme.TextPrimary;
        mainLabel.Font = new Font("Segoe UI Semibold", 16f);
        mainLabel.AutoEllipsis = true;
        mainLabel.Text = "—";

        subLabel.Dock = DockStyle.Fill;
        subLabel.UseMnemonic = false;
        subLabel.ForeColor = ModernTheme.TextSecondary;
        subLabel.Font = new Font("Segoe UI", 8.25f);
        subLabel.AutoEllipsis = true;
        subLabel.Text = "—";

        card.Controls.Add(subLabel);
        card.Controls.Add(mainLabel);
        card.Controls.Add(title);
        return card;
    }

    private static Panel CreateMiniReadout(string caption, Label valueLabel)
    {
        Panel box = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgCard };
        Label title = new()
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 18,
            UseMnemonic = false,
            ForeColor = ModernTheme.TextMuted,
            Font = new Font("Segoe UI Semibold", 7.75f),
            TextAlign = ContentAlignment.MiddleCenter
        };
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.ForeColor = ModernTheme.TextPrimary;
        valueLabel.Font = new Font("Segoe UI Semibold", 14f);
        valueLabel.TextAlign = ContentAlignment.MiddleCenter;
        valueLabel.Text = "0.0°";
        box.Controls.Add(valueLabel);
        box.Controls.Add(title);
        return box;
    }

    private static Panel CreateIsoStat(string caption, Label valueLabel)
    {
        Panel box = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgCard };
        Label title = new()
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 20,
            UseMnemonic = false,
            ForeColor = ModernTheme.TextMuted,
            Font = new Font("Segoe UI Semibold", 7.75f),
            TextAlign = ContentAlignment.BottomCenter
        };
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.ForeColor = ModernTheme.TextPrimary;
        valueLabel.Font = new Font("Segoe UI Semibold", 16.5f);
        valueLabel.TextAlign = ContentAlignment.MiddleCenter;
        valueLabel.Text = "—";
        box.Controls.Add(valueLabel);
        box.Controls.Add(title);
        return box;
    }
}
