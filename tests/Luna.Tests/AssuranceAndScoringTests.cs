using Luna.Core.Assurance;
using Luna.Core.Models;
using Luna.Core.Simulation;
using Luna.Core.Validation;
using Xunit;

namespace Luna.Tests;

public sealed class AssuranceAndScoringTests
{
    [Fact]
    public void VerificationEngine_All14TraceabilityTestsPass()
    {
        IReadOnlyList<TraceabilityRecord> rtm = VerificationEngine.RunVerificationSuite();

        Assert.Equal(14, rtm.Count);
        Assert.All(rtm, record => Assert.True(record.Passed, $"{record.TestCaseId} failed: {record.ObservedResult}"));
        Assert.Equal(14, rtm.Select(r => r.RequirementId).Distinct().Count());
        Assert.Equal(14, rtm.Select(r => r.TestCaseId).Distinct().Count());
    }

    [Fact]
    public void RiskAndSprManager_ProvidesFmecaRegisterAndAdvancesSprLifecycle()
    {
        IReadOnlyList<RiskItem> risks = RiskAndSprManager.GetDefaultFmecaRegister();
        Assert.Equal(8, risks.Count);
        Assert.All(risks, r => Assert.True(r.RiskScore > 0));
        Assert.Contains(risks, r => r.RiskLevel is "Kritik" or "Yüksek");

        MissionValidationSummary summary = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.CombinedMultiFault));
        List<SoftwareProblemReport> sprs = RiskAndSprManager.GenerateSprsFromValidation(summary);

        Assert.NotEmpty(sprs);
        SoftwareProblemReport first = sprs[0];
        Assert.Equal(SprStatus.Open, first.Status);
        Assert.Equal("Açık", RiskAndSprManager.GetStatusLabel(first.Status));

        Assert.True(RiskAndSprManager.AdvanceStatus(first));
        Assert.Equal(SprStatus.Investigating, first.Status);

        Assert.True(RiskAndSprManager.AdvanceStatus(first));
        Assert.Equal(SprStatus.Resolved, first.Status);

        Assert.True(RiskAndSprManager.AdvanceStatus(first));
        Assert.Equal(SprStatus.VerifiedClosed, first.Status);

        Assert.False(RiskAndSprManager.AdvanceStatus(first));
    }

    [Fact]
    public void MissionScoreCalculator_EnforcesEcssSeverityPenaltiesAndFlightReadinessGates()
    {
        IReadOnlyList<TraceabilityRecord> rtm = VerificationEngine.RunVerificationSuite();

        MissionQualityMetrics clean = MissionScoreCalculator.Calculate(
            TelemetryValidator.ValidateMission(MissionSimulator.Simulate(MissionScenarioPreset.Normal)), rtm);
        MissionQualityMetrics minorFault = MissionScoreCalculator.Calculate(
            TelemetryValidator.ValidateMission(MissionSimulator.Simulate(MissionScenarioPreset.HighLatency)), rtm);
        MissionQualityMetrics criticalSingle = MissionScoreCalculator.Calculate(
            TelemetryValidator.ValidateMission(MissionSimulator.Simulate(MissionScenarioPreset.BatteryCritical)), rtm);
        MissionQualityMetrics combined = MissionScoreCalculator.Calculate(
            TelemetryValidator.ValidateMission(MissionSimulator.Simulate(MissionScenarioPreset.CombinedMultiFault)), rtm);

        Assert.Equal(100.0, clean.OverallAssuranceScore);
        Assert.StartsWith("A+", clean.Grade, StringComparison.Ordinal);

        Assert.True(minorFault.OverallAssuranceScore < 100.0 && minorFault.OverallAssuranceScore >= 85.0);

        // ECSS gate: any Critical fault caps score <= 68 and forbids "Flight Ready"
        Assert.True(criticalSingle.OverallAssuranceScore <= 68.0);
        Assert.StartsWith("C", criticalSingle.Grade, StringComparison.Ordinal);

        // Multiple Critical + Major faults drop mission to F (Not Flight Ready)
        Assert.True(combined.OverallAssuranceScore <= 42.0);
        Assert.StartsWith("F", combined.Grade, StringComparison.Ordinal);
    }
}
