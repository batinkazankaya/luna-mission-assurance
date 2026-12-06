using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Luna.Core.Standards;

namespace Luna.App.Controls;

/// <summary>
/// Live Standards &amp; Code Quality Audit View (ISO/IEC 25010, MISRA-C, CycloneDX SBOM, and live dotnet test + Coverlet runner).
/// </summary>
internal sealed class StandardsAuditView : Panel
{
    private readonly ScoreRingControl qualityRing = new();
    private readonly Label statFiles = new();
    private readonly Label statLoc = new();
    private readonly Label statMisra = new();
    private readonly Label statSbom = new();
    private readonly Label statLiveTests = new();
    private readonly Label testRunnerStatus = new();

    private readonly ModernButton runTestsButton = new();
    private readonly ModernButton tabCompliance = new();
    private readonly ModernButton tabFiles = new();
    private readonly ModernButton tabMisra = new();
    private readonly ModernButton tabSbom = new();

    private readonly DataGridView complianceGrid = new();
    private readonly DataGridView filesGrid = new();
    private readonly DataGridView misraGrid = new();
    private readonly DataGridView sbomGrid = new();

    private string? repoRoot;
    private RepositoryQualityReport? currentQuality;
    private SbomAuditSummary? currentSbom;
    private bool testRunInProgress;

    public StandardsAuditView()
    {
        Dock = DockStyle.Fill;
        BackColor = ModernTheme.BgWindow;

        ConfigureGrids();

        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = ModernTheme.BgWindow };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Top executive quality banner
        RoundedCard banner = new() { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 12), Margin = new Padding(0, 0, 0, 10) };
        TableLayoutPanel bannerCols = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = ModernTheme.BgCard };
        bannerCols.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 134));
        bannerCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bannerCols.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 214));

        qualityRing.Dock = DockStyle.Fill;

        TableLayoutPanel stats = new() { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = ModernTheme.BgCard, Padding = new Padding(6, 14, 6, 8) };
        for (int i = 0; i < 5; i++)
        {
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        }

        stats.Controls.Add(CreateStat("C# / C11 DOSYA", statFiles), 0, 0);
        stats.Controls.Add(CreateStat("KOD SATIRI (LOC)", statLoc), 1, 0);
        stats.Controls.Add(CreateStat("MISRA-C İHLAL", statMisra), 2, 0);
        stats.Controls.Add(CreateStat("SBOM ÇAKIŞMA", statSbom), 3, 0);
        stats.Controls.Add(CreateStat("xUnit & KAPSA", statLiveTests), 4, 0);

        Panel actionStack = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgCard, Padding = new Padding(12, 4, 0, 2) };
        runTestsButton.Text = "▶ Gerçek xUnit + Coverage";
        runTestsButton.Dock = DockStyle.Top;
        runTestsButton.Height = 36;
        runTestsButton.Variant = ButtonVariant.Primary;
        runTestsButton.Click += async (_, _) => await RunLiveDotnetTestsAsync().ConfigureAwait(true);

        Panel gap = new() { Dock = DockStyle.Top, Height = 8, BackColor = ModernTheme.BgCard };

        ModernButton sbomExportBtn = new()
        {
            Text = "CycloneDX SBOM Kaydet",
            Dock = DockStyle.Top,
            Height = 34,
            Variant = ButtonVariant.Secondary
        };
        sbomExportBtn.Click += (_, _) => ExportSbomFile();

        testRunnerStatus.Dock = DockStyle.Bottom;
        testRunnerStatus.Height = 22;
        testRunnerStatus.UseMnemonic = false;
        testRunnerStatus.ForeColor = ModernTheme.TextMuted;
        testRunnerStatus.Font = new Font("Segoe UI", 7.75f);
        testRunnerStatus.TextAlign = ContentAlignment.MiddleCenter;
        testRunnerStatus.Text = "Canlı depo taraması hazır";

        actionStack.Controls.Add(testRunnerStatus);
        actionStack.Controls.Add(sbomExportBtn);
        actionStack.Controls.Add(gap);
        actionStack.Controls.Add(runTestsButton);

        bannerCols.Controls.Add(qualityRing, 0, 0);
        bannerCols.Controls.Add(stats, 1, 0);
        bannerCols.Controls.Add(actionStack, 2, 0);
        banner.Controls.Add(bannerCols);

        // Middle sub-tab bar
        Panel subBar = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgWindow, Padding = new Padding(0, 4, 0, 4) };
        FlowLayoutPanel tabs = new() { Dock = DockStyle.Left, Width = 780, WrapContents = false, BackColor = ModernTheme.BgWindow };

        tabCompliance.Text = "6 Standart Karnesi";
        tabCompliance.Size = new Size(168, 34);
        tabCompliance.Variant = ButtonVariant.Secondary;
        tabCompliance.Margin = new Padding(0, 0, 8, 0);
        tabCompliance.Click += (_, _) => SelectSubTab(0);

        tabFiles.Text = "ISO 25010 Kod Metrikleri";
        tabFiles.Size = new Size(188, 34);
        tabFiles.Variant = ButtonVariant.Secondary;
        tabFiles.Margin = new Padding(0, 0, 8, 0);
        tabFiles.Click += (_, _) => SelectSubTab(1);

        tabMisra.Text = "MISRA-C Firmware (6/6)";
        tabMisra.Size = new Size(182, 34);
        tabMisra.Variant = ButtonVariant.Secondary;
        tabMisra.Margin = new Padding(0, 0, 8, 0);
        tabMisra.Click += (_, _) => SelectSubTab(2);

        tabSbom.Text = "CycloneDX SBOM";
        tabSbom.Size = new Size(156, 34);
        tabSbom.Variant = ButtonVariant.Secondary;
        tabSbom.Click += (_, _) => SelectSubTab(3);

        tabs.Controls.Add(tabCompliance);
        tabs.Controls.Add(tabFiles);
        tabs.Controls.Add(tabMisra);
        tabs.Controls.Add(tabSbom);

        ModernButton rescanBtn = new()
        {
            Text = "Depoyu Yeniden Tara",
            Size = new Size(162, 34),
            Dock = DockStyle.Right,
            Variant = ButtonVariant.Secondary
        };
        rescanBtn.Click += (_, _) => RefreshScan();

        subBar.Controls.Add(rescanBtn);
        subBar.Controls.Add(tabs);

        RoundedCard tableHost = new() { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = Padding.Empty };
        tableHost.Controls.Add(complianceGrid);
        tableHost.Controls.Add(filesGrid);
        tableHost.Controls.Add(misraGrid);
        tableHost.Controls.Add(sbomGrid);

        layout.Controls.Add(banner, 0, 0);
        layout.Controls.Add(subBar, 0, 1);
        layout.Controls.Add(tableHost, 0, 2);
        Controls.Add(layout);

        SelectSubTab(0);
        RefreshScan();
    }

    public void SelectSubTab(int index)
    {
        tabCompliance.IsActive = index == 0;
        tabFiles.IsActive = index == 1;
        tabMisra.IsActive = index == 2;
        tabSbom.IsActive = index == 3;

        complianceGrid.Visible = index == 0;
        filesGrid.Visible = index == 1;
        misraGrid.Visible = index == 2;
        sbomGrid.Visible = index == 3;
    }

    public void RefreshScan()
    {
        repoRoot = LocateRepositoryRoot();
        if (repoRoot == null)
        {
            statFiles.Text = "—";
            statLoc.Text = "—";
            statMisra.Text = "—";
            statSbom.Text = "—";
            statLiveTests.Text = "Repo yok";
            testRunnerStatus.Text = "LunaMissionAssurance.sln bulunamadı";
            return;
        }

        currentQuality = CodeQualityScanner.ScanRepository(repoRoot);
        currentSbom = SbomAnalyzer.AnalyzeRepository(repoRoot);
        IReadOnlyList<StandardComplianceItem> compliance = StandardsComplianceEvaluator.Evaluate(repoRoot, currentQuality, currentSbom);

        qualityRing.SetScore(currentQuality.Iso25010Score, currentQuality.Iso25010Score >= 85.0 ? "A+" : "A");
        statFiles.Text = string.Create(CultureInfo.InvariantCulture, $"{currentQuality.CSharpFileCount} / {currentQuality.CFileCount}");
        statLoc.Text = currentQuality.TotalCodeLines.ToString("N0", CultureInfo.InvariantCulture);

        int misraViolations = currentQuality.MisraChecks.Sum(m => m.Violations);
        statMisra.Text = misraViolations == 0 ? "0 İhlal" : string.Create(CultureInfo.InvariantCulture, $"{misraViolations} İhlal");
        statMisra.ForeColor = misraViolations == 0 ? ModernTheme.StatusOk : ModernTheme.AccentCoral;

        statSbom.Text = currentSbom.LicenseConflicts == 0 ? "0 Çakışma" : string.Create(CultureInfo.InvariantCulture, $"{currentSbom.LicenseConflicts} Çakışma");
        statSbom.ForeColor = currentSbom.LicenseConflicts == 0 ? ModernTheme.StatusOk : ModernTheme.AccentCoral;

        // Read existing Coverlet report if already present on disk
        UpdateCoverageBadgeFromDisk(repoRoot);

        // Populate grids
        complianceGrid.Rows.Clear();
        foreach (StandardComplianceItem item in compliance)
        {
            int idx = complianceGrid.Rows.Add(
                item.StandardCode,
                item.Domain,
                item.VerifiedArtifacts,
                string.Create(CultureInfo.InvariantCulture, $"%{item.CompliancePercent:F0}"),
                item.Compliant ? "● UYUMLU" : "● EKSİK");
            complianceGrid.Rows[idx].Cells[4].Style.ForeColor = item.Compliant ? ModernTheme.StatusOk : ModernTheme.AccentCoral;
        }

        filesGrid.Rows.Clear();
        foreach (FileQualityMetric m in currentQuality.FileMetrics.OrderByDescending(f => f.CodeLines))
        {
            int idx = filesGrid.Rows.Add(
                m.RelativePath,
                m.Language,
                m.CodeLines,
                m.CommentLines,
                m.CyclomaticComplexity,
                string.Create(CultureInfo.InvariantCulture, $"{m.MaintainabilityIndex:F1}"),
                m.Status);
            filesGrid.Rows[idx].Cells[6].Style.ForeColor = m.MaintainabilityIndex >= 70.0
                ? ModernTheme.StatusOk
                : (m.MaintainabilityIndex >= 55.0 ? ModernTheme.AccentAmber : ModernTheme.AccentCoral);
        }

        misraGrid.Rows.Clear();
        int misraPassed = 0;
        foreach (MisraRuleCheck check in currentQuality.MisraChecks)
        {
            if (check.Passed)
            {
                misraPassed++;
            }

            int idx = misraGrid.Rows.Add(
                check.RuleId,
                check.StandardRef,
                check.Description,
                check.Violations,
                check.Evidence,
                check.Passed ? "● GEÇTİ" : "● İHLAL");
            misraGrid.Rows[idx].Cells[5].Style.ForeColor = check.Passed ? ModernTheme.StatusOk : ModernTheme.AccentCoral;
        }

        tabMisra.Text = string.Create(CultureInfo.InvariantCulture, $"MISRA-C Firmware ({misraPassed}/{currentQuality.MisraChecks.Count})");

        sbomGrid.Rows.Clear();
        foreach (SbomComponent comp in currentSbom.Components)
        {
            int idx = sbomGrid.Rows.Add(
                comp.Name,
                comp.Version,
                comp.Scope,
                comp.License,
                comp.SourceProject,
                comp.LicenseCompatible ? "● UYUMLU" : "● ÇAKIŞMA");
            sbomGrid.Rows[idx].Cells[5].Style.ForeColor = comp.LicenseCompatible ? ModernTheme.StatusOk : ModernTheme.AccentCoral;
        }

        testRunnerStatus.Text = string.Create(CultureInfo.InvariantCulture, $"Son tarama: {DateTime.Now:HH:mm:ss} · {currentQuality.FileMetrics.Count} dosya");
    }

    private void UpdateCoverageBadgeFromDisk(string root)
    {
        string testResultsDir = Path.Combine(root, "TestResults");
        if (!Directory.Exists(testResultsDir))
        {
            statLiveTests.Text = "Hazır";
            statLiveTests.ForeColor = ModernTheme.AccentPrimaryHover;
            return;
        }

        FileInfo? latestCov = new DirectoryInfo(testResultsDir)
            .EnumerateFiles("coverage.cobertura.xml", SearchOption.AllDirectories)
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault();

        if (latestCov == null)
        {
            statLiveTests.Text = "Hazır";
            statLiveTests.ForeColor = ModernTheme.AccentPrimaryHover;
            return;
        }

        try
        {
            XDocument doc = XDocument.Load(latestCov.FullName);
            string? rateAttr = doc.Root?.Attribute("line-rate")?.Value;
            if (double.TryParse(rateAttr, NumberStyles.Float, CultureInfo.InvariantCulture, out double rate))
            {
                double pct = rate * 100.0;
                statLiveTests.Text = string.Create(CultureInfo.InvariantCulture, $"%{pct:F1} Kapsa");
                statLiveTests.ForeColor = pct >= 80.0 ? ModernTheme.StatusOk : ModernTheme.AccentAmber;
            }
        }
        catch (Exception ex) when (ex is IOException or System.Xml.XmlException)
        {
            statLiveTests.Text = "Hazır";
        }
    }

    private async Task RunLiveDotnetTestsAsync()
    {
        if (testRunInProgress || repoRoot == null)
        {
            return;
        }

        string testProj = Path.Combine(repoRoot, "tests", "Luna.Tests", "Luna.Tests.csproj");
        if (!File.Exists(testProj))
        {
            MessageBox.Show(this, "tests/Luna.Tests/Luna.Tests.csproj bulunamadı.", "Canlı Test Çalıştırıcı");
            return;
        }

        testRunInProgress = true;
        runTestsButton.Text = "Çalıştırılıyor...";
        testRunnerStatus.Text = "dotnet test + Coverlet çalışıyor...";
        statLiveTests.Text = "Test...";
        statLiveTests.ForeColor = ModernTheme.AccentAmber;

        try
        {
            (int exitCode, string output) = await Task.Run(() => ExecuteDotnetTest(repoRoot, testProj)).ConfigureAwait(true);
            UpdateCoverageBadgeFromDisk(repoRoot);

            if (exitCode == 0)
            {
                testRunnerStatus.Text = "✓ Tüm xUnit testleri geçti (Coverlet güncellendi)";
                testRunnerStatus.ForeColor = ModernTheme.StatusOk;
            }
            else
            {
                testRunnerStatus.Text = "✗ Test koşusunda hata oluştu";
                testRunnerStatus.ForeColor = ModernTheme.AccentCoral;
                MessageBox.Show(this, output, "dotnet test çıktısı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            testRunInProgress = false;
            runTestsButton.Text = "▶ Gerçek xUnit + Coverage";
        }
    }

    private static (int ExitCode, string Output) ExecuteDotnetTest(string root, string testProj)
    {
        string? dotnetPath = ResolveDotnetExecutablePath();
        if (dotnetPath == null)
        {
            return (-1, "dotnet.exe sabit kurulum yolunda bulunamadı (%ProgramFiles%\\dotnet\\dotnet.exe).");
        }

        ProcessStartInfo psi = new()
        {
            FileName = dotnetPath,
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("test");
        psi.ArgumentList.Add(testProj);
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add("Release");
        psi.ArgumentList.Add("--collect:XPlat Code Coverage");
        psi.ArgumentList.Add("--results-directory");
        psi.ArgumentList.Add(Path.Combine(root, "TestResults"));
        psi.ArgumentList.Add("--verbosity");
        psi.ArgumentList.Add("minimal");

        using Process? proc = Process.Start(psi);
        if (proc == null)
        {
            return (-1, "dotnet işlemi başlatılamadı.");
        }

        string stdOut = proc.StandardOutput.ReadToEnd();
        string stdErr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(60000);
        return (proc.ExitCode, stdOut + Environment.NewLine + stdErr);
    }

    private static string? ResolveDotnetExecutablePath()
    {
        string[] candidates =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "dotnet", "dotnet.exe"),
            Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? string.Empty, "dotnet.exe")
        ];

        foreach (string candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Path.IsPathRooted(candidate) && File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    private void ExportSbomFile()
    {
        if (currentSbom == null)
        {
            return;
        }

        using SaveFileDialog dialog = new()
        {
            Filter = "CycloneDX SBOM (*.json)|*.json",
            FileName = "luna-sbom.cdx.json"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        string json = SbomAnalyzer.ExportCycloneDxJson(currentSbom);
        File.WriteAllText(dialog.FileName, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        MessageBox.Show(
            this,
            $"CycloneDX 1.5 SBOM kaydedildi ({currentSbom.TotalComponents} bileşen, {currentSbom.LicenseConflicts} lisans çakışması).",
            "CycloneDX SBOM");
    }

    private void ConfigureGrids()
    {
        ModernTheme.StyleDataGrid(complianceGrid);
        complianceGrid.Columns.Add("cStd", "Standart");
        complianceGrid.Columns.Add("cDom", "Kapsam Alanı");
        complianceGrid.Columns.Add("cEvd", "Doğrulanan Kanıtlar & Dosyalar");
        complianceGrid.Columns.Add("cPct", "Uyum");
        complianceGrid.Columns.Add("cSt", "Durum");
        complianceGrid.Columns[0].FillWeight = 20;
        complianceGrid.Columns[1].FillWeight = 26;
        complianceGrid.Columns[2].FillWeight = 34;
        complianceGrid.Columns[3].FillWeight = 8;
        complianceGrid.Columns[4].FillWeight = 12;

        ModernTheme.StyleDataGrid(filesGrid);
        filesGrid.Columns.Add("fPath", "Kaynak Dosya");
        filesGrid.Columns.Add("fLang", "Dil");
        filesGrid.Columns.Add("fLoc", "Kod (LOC)");
        filesGrid.Columns.Add("fCom", "Yorum");
        filesGrid.Columns.Add("fCyc", "Karmaşıklık");
        filesGrid.Columns.Add("fMi", "Bakım İndeksi");
        filesGrid.Columns.Add("fSt", "ISO 25010");
        filesGrid.Columns[0].FillWeight = 36;
        filesGrid.Columns[1].FillWeight = 13;
        filesGrid.Columns[2].FillWeight = 10;
        filesGrid.Columns[3].FillWeight = 9;
        filesGrid.Columns[4].FillWeight = 10;
        filesGrid.Columns[5].FillWeight = 11;
        filesGrid.Columns[6].FillWeight = 11;

        ModernTheme.StyleDataGrid(misraGrid);
        misraGrid.Columns.Add("mId", "Kural ID");
        misraGrid.Columns.Add("mStd", "Standart");
        misraGrid.Columns.Add("mDesc", "Gömülü Güvenlik Kuralı (C11 Firmware)");
        misraGrid.Columns.Add("mVio", "İhlal");
        misraGrid.Columns.Add("mEv", "Tarama Kanıtı");
        misraGrid.Columns.Add("mSt", "Sonuç");
        misraGrid.Columns[0].FillWeight = 13;
        misraGrid.Columns[1].FillWeight = 18;
        misraGrid.Columns[2].FillWeight = 32;
        misraGrid.Columns[3].FillWeight = 7;
        misraGrid.Columns[4].FillWeight = 20;
        misraGrid.Columns[5].FillWeight = 10;

        ModernTheme.StyleDataGrid(sbomGrid);
        sbomGrid.Columns.Add("bName", "Bileşen / Paket");
        sbomGrid.Columns.Add("bVer", "Sürüm");
        sbomGrid.Columns.Add("bScope", "Kapsam");
        sbomGrid.Columns.Add("bLic", "SPDX Lisans");
        sbomGrid.Columns.Add("bProj", "Proje");
        sbomGrid.Columns.Add("bComp", "Lisans Uyumu");
        sbomGrid.Columns[0].FillWeight = 30;
        sbomGrid.Columns[1].FillWeight = 11;
        sbomGrid.Columns[2].FillWeight = 14;
        sbomGrid.Columns[3].FillWeight = 15;
        sbomGrid.Columns[4].FillWeight = 18;
        sbomGrid.Columns[5].FillWeight = 12;
    }

    private static string? LocateRepositoryRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && dir != null; depth++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "LunaMissionAssurance.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private static Panel CreateStat(string caption, Label valueLabel)
    {
        Panel box = new() { Dock = DockStyle.Fill, BackColor = ModernTheme.BgCard };
        Label title = new()
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 20,
            UseMnemonic = false,
            ForeColor = ModernTheme.TextMuted,
            Font = new Font("Segoe UI Semibold", 7.5f),
            TextAlign = ContentAlignment.BottomCenter
        };
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.UseMnemonic = false;
        valueLabel.ForeColor = ModernTheme.TextPrimary;
        valueLabel.Font = new Font("Segoe UI Semibold", 15f);
        valueLabel.TextAlign = ContentAlignment.MiddleCenter;
        valueLabel.Text = "—";
        box.Controls.Add(valueLabel);
        box.Controls.Add(title);
        return box;
    }
}
