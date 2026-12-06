using Luna.Core.Models;
using Luna.Core.Simulation;
using Xunit;

namespace Luna.Tests;

public sealed class MissionSimulatorTests
{
    [Fact]
    public void NormalScenario_GeneratesCompletePhysicsConsistentMission()
    {
        IReadOnlyList<TelemetryPacket> frames = MissionSimulator.Simulate(MissionScenarioPreset.Normal);

        Assert.Equal(61, frames.Count);
        Assert.Equal(SatelliteState.Idle, frames[0].SatelliteState);
        Assert.Equal(SatelliteState.Recovery, frames[^1].SatelliteState);
        Assert.Contains(frames, f => f.SatelliteState == SatelliteState.Ascent);
        Assert.Contains(frames, f => f.SatelliteState == SatelliteState.Separation);
        Assert.Contains(frames, f => f.SatelliteState == SatelliteState.PayloadDescent);

        // ISA barometric pressure must drop near apogee
        TelemetryPacket start = frames[0];
        TelemetryPacket apogee = frames[30];
        Assert.True(apogee.AltitudeM > 600.0);
        Assert.True(apogee.PressurePa < start.PressurePa);
        Assert.True(frames[^1].BatteryVoltageV < start.BatteryVoltageV);
        Assert.All(frames, f => Assert.True(f.HasCrc && f.CrcValid));
    }

    [Theory]
    [InlineData(MissionScenarioPreset.Normal)]
    [InlineData(MissionScenarioPreset.PacketLoss)]
    [InlineData(MissionScenarioPreset.HighLatency)]
    [InlineData(MissionScenarioPreset.CorruptedFrame)]
    [InlineData(MissionScenarioPreset.OutOfOrder)]
    [InlineData(MissionScenarioPreset.TemperatureSensorFault)]
    [InlineData(MissionScenarioPreset.CrcMismatch)]
    [InlineData(MissionScenarioPreset.BaroGpsMismatch)]
    [InlineData(MissionScenarioPreset.BatteryCritical)]
    [InlineData(MissionScenarioPreset.CombinedMultiFault)]
    public void AllPresetScenarios_HaveDisplayNamesAndProduceFrames(MissionScenarioPreset preset)
    {
        string name = MissionSimulator.GetScenarioDisplayName(preset);
        IReadOnlyList<TelemetryPacket> frames = MissionSimulator.Simulate(preset);

        Assert.False(string.IsNullOrWhiteSpace(name));
        Assert.NotEmpty(frames);
    }

    [Fact]
    public void CustomFaultConfig_SupportsDurationPeakAndNoCrc()
    {
        FaultInjectionConfig config = new()
        {
            DurationSeconds = 20,
            PeakAltitudeM = 300.0,
            IncludeCrc = false,
            ActiveFaults = MissionFaults.PressureSensorFault | MissionFaults.VelocitySpike | MissionFaults.OnboardErrorFlag
        };

        IReadOnlyList<TelemetryPacket> frames = MissionSimulator.Simulate(config);

        Assert.Equal(21, frames.Count);
        Assert.All(frames, f => Assert.False(f.HasCrc));
        Assert.Contains(frames, f => f.PressurePa < 30000.0);
        Assert.Contains(frames, f => Math.Abs(f.VerticalSpeedMs) > 120.0);
        Assert.Contains(frames, f => f.ErrorCode == "1010");
    }
}
