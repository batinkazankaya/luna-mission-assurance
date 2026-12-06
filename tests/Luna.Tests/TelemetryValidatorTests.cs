using Luna.Core.Models;
using Luna.Core.Simulation;
using Luna.Core.Validation;
using Xunit;

namespace Luna.Tests;

public sealed class TelemetryValidatorTests
{
    [Fact]
    public void ValidateMission_NormalScenario_HasZeroIssues()
    {
        IReadOnlyList<TelemetryPacket> frames = MissionSimulator.Simulate(MissionScenarioPreset.Normal);
        MissionValidationSummary summary = TelemetryValidator.ValidateMission(frames, "Normal");

        Assert.Equal(61, summary.TotalPackets);
        Assert.Equal(61, summary.ValidPackets);
        Assert.Equal(0, summary.AnomalousPackets);
        Assert.Equal(0, summary.TotalIssues);
        Assert.All(summary.PacketResults, r => Assert.True(r.IsNormal));
        Assert.All(summary.PacketResults, r => Assert.Equal("Normal", r.SummaryText));
    }

    [Fact]
    public void ValidateMission_DetectsLargeSequenceGapEfficiently()
    {
        TelemetryPacket first = MissionSimulator.Simulate(MissionScenarioPreset.Normal)[0];
        TelemetryPacket jump = MissionSimulator.Simulate(MissionScenarioPreset.Normal)[1];
        jump.PacketNumber = 250;

        MissionValidationSummary summary = TelemetryValidator.ValidateMission(new[] { first, jump });

        Assert.Equal(248, summary.MissingPacketCount);
        Assert.Contains(summary.PacketResults[1].Issues, i => i.RuleId == "VAL-01");
    }

    [Fact]
    public void ValidateMission_DetectsBatteryWarningAndCriticalLevels()
    {
        List<TelemetryPacket> frames = MissionSimulator.Simulate(MissionScenarioPreset.Normal).ToList();
        frames[5].BatteryVoltageV = 6.4;  // Warning (< 6.6V)
        frames[10].BatteryVoltageV = 5.5; // Critical (< 6.0V)

        MissionValidationSummary summary = TelemetryValidator.ValidateMission(frames);

        Assert.Equal(AnomalySeverity.Minor, summary.PacketResults[5].MaxSeverity);
        Assert.Equal(AnomalySeverity.Critical, summary.PacketResults[10].MaxSeverity);
        Assert.Contains(summary.PacketResults[5].Issues, i => i.RuleId == "VAL-10");
        Assert.Contains(summary.PacketResults[10].Issues, i => i.RuleId == "VAL-10");
    }

    [Fact]
    public void ValidateMission_CombinedMultiFault_TriggersAllExpectedRules()
    {
        IReadOnlyList<TelemetryPacket> frames = MissionSimulator.Simulate(MissionScenarioPreset.CombinedMultiFault);
        MissionValidationSummary summary = TelemetryValidator.ValidateMission(frames, "Karma");

        string[] ruleIds = summary.PacketResults
            .SelectMany(r => r.Issues)
            .Select(i => i.RuleId)
            .Distinct()
            .ToArray();

        Assert.Contains("VAL-01", ruleIds);
        Assert.Contains("VAL-03", ruleIds);
        Assert.Contains("VAL-05", ruleIds);
        Assert.Contains("VAL-06", ruleIds);
        Assert.Contains("VAL-08", ruleIds);
        Assert.Contains("VAL-10", ruleIds);
        Assert.True(summary.AnomalousPackets >= 5);
    }

    [Fact]
    public void ValidateMission_EmptyInput_HandledSafely()
    {
        MissionValidationSummary summary = TelemetryValidator.ValidateMission(Array.Empty<TelemetryPacket>());
        Assert.Equal(0, summary.TotalPackets);
        Assert.Equal(0, summary.TotalIssues);
    }
}
