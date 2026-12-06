using System.Text.Json;
using Luna.Core.Standards;
using Xunit;

namespace Luna.Tests;

public sealed class StandardsAndCommandTests
{
    private static string LocateRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "LunaMissionAssurance.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("LunaMissionAssurance.sln repository root not found.");
    }

    [Fact]
    public void CodeQualityScanner_ScansRealRepositoryWithZeroMisraViolations()
    {
        string root = LocateRepoRoot();
        RepositoryQualityReport report = CodeQualityScanner.ScanRepository(root);

        Assert.True(report.CSharpFileCount >= 10);
        Assert.True(report.CFileCount >= 6);
        Assert.True(report.TotalCodeLines > 1000);
        Assert.InRange(report.Iso25010Score, 60.0, 100.0);
        Assert.Equal(6, report.MisraChecks.Count);
        Assert.All(report.MisraChecks, check => Assert.True(check.Passed, $"{check.RuleId} failed: {check.Evidence}"));
    }

    [Fact]
    public void SbomAnalyzer_ExportsValidCycloneDx15WithZeroLicenseConflicts()
    {
        string root = LocateRepoRoot();
        SbomAuditSummary summary = SbomAnalyzer.AnalyzeRepository(root);

        Assert.True(summary.TotalComponents >= 4);
        Assert.Equal(0, summary.LicenseConflicts);

        string cdxJson = SbomAnalyzer.ExportCycloneDxJson(summary);
        using JsonDocument doc = JsonDocument.Parse(cdxJson);
        Assert.Equal("CycloneDX", doc.RootElement.GetProperty("bomFormat").GetString());
        Assert.Equal("1.5", doc.RootElement.GetProperty("specVersion").GetString());
        Assert.Equal(summary.TotalComponents, doc.RootElement.GetProperty("components").GetArrayLength());
    }

    [Fact]
    public void StandardsComplianceEvaluator_VerifiesAllSixStandards100Percent()
    {
        string root = LocateRepoRoot();
        RepositoryQualityReport quality = CodeQualityScanner.ScanRepository(root);
        SbomAuditSummary sbom = SbomAnalyzer.AnalyzeRepository(root);

        IReadOnlyList<StandardComplianceItem> items = StandardsComplianceEvaluator.Evaluate(root, quality, sbom);

        Assert.Equal(6, items.Count);
        Assert.All(items, item => Assert.True(item.Compliant, $"{item.StandardCode} non-compliant: {item.VerifiedArtifacts}"));
    }

    [Fact]
    public void SpacecraftCommandConsole_HandlesValidCommandsAndRejectsInvalidRhrhrh()
    {
        SpacecraftCommandConsole console = new();

        CommandAuditEntry sep = console.SendManualSeparation();
        Assert.Equal("SEP_ACK:1", sep.WireFrame);
        Assert.True(console.ManualSeparationTriggered);

        CommandAuditEntry apam = console.SendApamCommand();
        Assert.Equal("APAM_ACK:1", apam.WireFrame);
        Assert.True(console.ApamActivated);

        CommandAuditEntry okCode = console.SendRhrhrhCode("2b3g");
        Assert.Equal("S2D_ACK:2B3G", okCode.WireFrame);
        Assert.Equal("2B3G", console.ActiveRhrhrhCode);

        CommandAuditEntry badCode = console.SendRhrhrhCode("INVALID");
        Assert.Equal("REDDEDİLDİ", badCode.Status);
        Assert.Equal("2B3G", console.ActiveRhrhrhCode);

        console.LogSystemEvent("FAULT_INJECT", "UYARI", "Live fault injected");
        Assert.True(console.AuditLog.Count >= 8);

        console.ResetState();
        Assert.False(console.ManualSeparationTriggered);
        Assert.Equal("0G0G", console.ActiveRhrhrhCode);
    }
}
