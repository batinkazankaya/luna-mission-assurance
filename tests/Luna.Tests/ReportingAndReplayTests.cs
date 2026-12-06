using System.Text.Json;
using Luna.Core.Assurance;
using Luna.Core.Models;
using Luna.Core.Reporting;
using Luna.Core.Simulation;
using Luna.Core.Validation;
using Xunit;

namespace Luna.Tests;

public sealed class ReportingAndReplayTests
{
    private static readonly char[] LineSeparators = { '\r', '\n' };
    private static readonly string[] SilHeaderLines = { "# SIL header comment", "SEP_ACK:1" };
    private static readonly string[] CorruptTailLines = { "CORRUPT_LINE" };

    [Fact]
    public void HtmlReportGenerator_ProducesCompleteEscapedReportWithSvgAndTables()
    {
        IReadOnlyList<TelemetryPacket> packets = MissionSimulator.Simulate(MissionScenarioPreset.CombinedMultiFault);
        MissionValidationSummary summary = TelemetryValidator.ValidateMission(packets, "<script>alert(1)</script>");
        IReadOnlyList<TraceabilityRecord> rtm = VerificationEngine.RunVerificationSuite();
        IReadOnlyList<RiskItem> risks = RiskAndSprManager.GetDefaultFmecaRegister();
        List<SoftwareProblemReport> sprs = RiskAndSprManager.GenerateSprsFromValidation(summary);
        MissionQualityMetrics metrics = MissionScoreCalculator.Calculate(summary, rtm);

        string html = HtmlReportGenerator.Generate(packets, summary, rtm, risks, sprs, metrics);

        Assert.Contains("<!DOCTYPE html>", html, StringComparison.Ordinal);
        Assert.Contains("<svg", html, StringComparison.Ordinal);
        Assert.Contains("SPR-001", html, StringComparison.Ordinal);
        Assert.Contains("REQ-TEL-001", html, StringComparison.Ordinal);
        Assert.Contains("RSK-001", html, StringComparison.Ordinal);
        // XSS escaping check
        Assert.DoesNotContain("<script>alert(1)</script>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html, StringComparison.Ordinal);
    }

    [Fact]
    public void JsonReportExporter_ProducesValidStructuredJson()
    {
        IReadOnlyList<TelemetryPacket> packets = MissionSimulator.Simulate(MissionScenarioPreset.Normal);
        MissionValidationSummary summary = TelemetryValidator.ValidateMission(packets, "Normal");
        IReadOnlyList<TraceabilityRecord> rtm = VerificationEngine.RunVerificationSuite();
        IReadOnlyList<RiskItem> risks = RiskAndSprManager.GetDefaultFmecaRegister();
        List<SoftwareProblemReport> sprs = RiskAndSprManager.GenerateSprsFromValidation(summary);
        MissionQualityMetrics metrics = MissionScoreCalculator.Calculate(summary, rtm);

        string json = JsonReportExporter.Serialize(summary, rtm, risks, sprs, metrics);
        using JsonDocument doc = JsonDocument.Parse(json);

        Assert.Equal("2.0.0", doc.RootElement.GetProperty("SchemaVersion").GetString());
        Assert.Equal(14, doc.RootElement.GetProperty("RequirementsTraceabilityMatrix").GetArrayLength());
        Assert.Equal(8, doc.RootElement.GetProperty("FmecaRisks").GetArrayLength());
    }

    [Fact]
    public void ReplayCsvService_RoundTripsUnityReplayAndRawSilTelemetry()
    {
        IReadOnlyList<TelemetryPacket> packets = MissionSimulator.Simulate(MissionScenarioPreset.Normal);

        string unityCsv = ReplayCsvService.BuildUnityReplayCsv(packets);
        string[] unityLines = unityCsv.Split(LineSeparators, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(ReplayCsvService.IsValidUnityReplayHeader(unityLines[0]));
        Assert.False(ReplayCsvService.IsValidUnityReplayHeader("invalid,header"));
        Assert.Equal(62, unityLines.Length);

        string rawCsv = ReplayCsvService.BuildRawTelemetryCsv(packets, includeCrc: true);
        string[] rawLines = rawCsv.Split(LineSeparators, StringSplitOptions.RemoveEmptyEntries);
        IReadOnlyList<TelemetryPacket> reloaded = ReplayCsvService.LoadRawTelemetryLines(
            SilHeaderLines.Concat(rawLines).Concat(CorruptTailLines));

        Assert.Equal(62, reloaded.Count);
        Assert.True(reloaded[0].IsStructurallyValid);
        Assert.True(reloaded[0].CrcValid);
        Assert.False(reloaded[^1].IsStructurallyValid);
    }
}
